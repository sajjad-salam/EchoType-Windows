using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using EchoType.Native;

namespace EchoType.Input;

/// <summary>
/// Text shortcuts in any app: remembers the word being typed (via a second low-level
/// keyboard hook, translated with the foreground window's keyboard layout) and, when
/// Space follows a trigger, swallows that Space, erases the trigger with Backspace and
/// pastes the ordered text/image expansion plus a space through the clipboard.
/// The same hook tracks typed arithmetic and inserts its result after an equals sign.
///
/// The word is forgotten on anything that may move the caret or change the target:
/// Enter, Tab, arrows and other non-character keys, Ctrl/Alt/Win shortcuts, mouse
/// clicks and foreground window changes. Our own windows never expand, so triggers
/// can be typed into the editor. Text shortcuts ignore injected input.
///
/// Both hooks live on a dedicated thread that does nothing but pump their messages.
/// Windows waits for every low-level hook on every key and mouse move, so hooks on the
/// busy UI thread (WebView2, paste sleeps) stall input system-wide, and Windows then
/// silently drops them. The Backspace/paste is sent from another thread, outside any
/// hook callback: the injected keys pass through these hooks too, and a callback that
/// waits on them blocks the whole input queue.
/// </summary>
internal sealed class TextExpander : IDisposable {

    private const int BufferSize = 64;
    private sealed record Entry(string Trigger, TextShortcutPart[] Parts);

    /// <summary>Enables Space-triggered shortcuts independently of the calculator.</summary>
    public volatile bool Enabled;

    /// <summary>
    /// Raised on a thread-pool thread for a double right-click anywhere. It lives here because this
    /// class already owns the app's one mouse hook. The clicks still reach the app under the cursor.
    /// </summary>
    public event Action? RightDoubleClicked;

    private NativeMethods.LowLevelKeyboardProc? _keyProc;
    private NativeMethods.LowLevelMouseProc? _mouseProc;
    private IntPtr _keyHook;
    private IntPtr _mouseHook;
    private Thread? _hookThread;
    private uint _hookThreadId;
    private Thread? _sender;
    private BlockingCollection<Entry>? _pending;
    private volatile Entry[] _entries = [];
    /// <summary>Set from the UI thread; the hook thread clears the word on its next key.</summary>
    private volatile bool _resetRequested;
    private int _inputVersion;
    // Only touched on the hook thread:
    private readonly char[] _buffer = new char[BufferSize];
    private int _length;
    private readonly InlineCalculator _calculator = new();
    private readonly byte[] _keyState = new byte[256];
    private readonly char[] _chars = new char[8];
    private IntPtr _lastForeground;
    private bool _swallowSpaceUp;
    private uint? _calculatorEqualsKey;
    private bool _rightClickPending;
    private uint _rightClickTime;
    private NativeMethods.POINT _rightClickAt;

    public bool Start(IEnumerable<TextShortcut> shortcuts, bool enabled) {
        Stop();
        Update(shortcuts, enabled);
        _pending = new BlockingCollection<Entry>();
        _sender = new Thread(SendLoop) { IsBackground = true, Name = "EchoType text shortcuts (send)" };
        _sender.SetApartmentState(ApartmentState.STA);
        _sender.Start(_pending);
        using var ready = new ManualResetEventSlim();
        _hookThread = new Thread(HookLoop) {
            IsBackground = true,
            Priority = ThreadPriority.Highest,
            Name = "EchoType text shortcuts (hook)",
        };
        _hookThread.Start(ready);
        ready.Wait(TimeSpan.FromSeconds(5));
        return _keyHook != IntPtr.Zero;
    }

    public void Update(IEnumerable<TextShortcut> shortcuts, bool enabled) {
        _entries = shortcuts
            .Select(s => new Entry(
                s.Trigger.Trim().ToLowerInvariant(),
                s.ContentParts().Select(p => p.Clone()).ToArray()))
            .Where(e => TextShortcut.IsValidTrigger(e.Trigger) && e.Parts.Length > 0)
            .GroupBy(e => e.Trigger)
            .Select(g => g.First())
            .ToArray();
        Enabled = enabled;
        _resetRequested = true;
    }

    public void Stop() {
        Interlocked.Increment(ref _inputVersion);
        if (_hookThread != null) {
            NativeMethods.PostThreadMessageW(_hookThreadId, NativeMethods.WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _hookThread.Join(TimeSpan.FromSeconds(1));
            _hookThread = null;
        }
        if (_pending != null) {
            _pending.CompleteAdding();
            _sender?.Join(TimeSpan.FromSeconds(1));
            _pending = null;
            _sender = null;
        }
    }

    private void HookLoop(object? state) {
        var ready = (ManualResetEventSlim)state!;
        _hookThreadId = NativeMethods.GetCurrentThreadId();
        _keyProc = KeyboardCallback;
        _mouseProc = MouseCallback;
        _keyHook = NativeMethods.SetWindowsHookExW(NativeMethods.WH_KEYBOARD_LL, _keyProc, IntPtr.Zero, 0);
        if (_keyHook == IntPtr.Zero) {
            Log.Write($"text-shortcuts: hook install failed (error {Marshal.GetLastWin32Error()})");
            ready.Set();
            return;
        }
        // Clicks only reset the remembered word; without this hook expansion still works.
        _mouseHook = NativeMethods.SetWindowsHookExMouse(NativeMethods.WH_MOUSE_LL, _mouseProc, IntPtr.Zero, 0);
        Log.Write("text-shortcuts: hook installed on its own thread (" + _entries.Length
            + " shortcuts, enabled=" + Enabled + ")");
        ready.Set();
        // Low-level hooks are called from inside GetMessage; nothing else is posted here.
        while (NativeMethods.GetMessageW(out _, IntPtr.Zero, 0, 0) > 0) {
        }
        NativeMethods.UnhookWindowsHookEx(_keyHook);
        if (_mouseHook != IntPtr.Zero) {
            NativeMethods.UnhookWindowsHookEx(_mouseHook);
        }
        _keyHook = IntPtr.Zero;
        _mouseHook = IntPtr.Zero;
        Log.Write("text-shortcuts: hook removed");
    }

    private IntPtr KeyboardCallback(int nCode, IntPtr wParam, IntPtr lParam) {
        try {
            if (nCode >= 0 && _keyProc != null && HandleKey(wParam, lParam)) {
                return new IntPtr(1);
            }
        } catch (Exception ex) {
            ThreadPool.QueueUserWorkItem(
                static state => Log.Write("text-shortcuts: hook callback error: " + (string)state!),
                ex.Message);
        }
        return NativeMethods.CallNextHookEx(_keyHook, nCode, wParam, lParam);
    }

    private IntPtr MouseCallback(int nCode, IntPtr wParam, IntPtr lParam) {
        if (nCode >= 0) {
            uint msg = (uint)wParam.ToInt64();
            if (msg is NativeMethods.WM_LBUTTONDOWN or NativeMethods.WM_RBUTTONDOWN or NativeMethods.WM_MBUTTONDOWN) {
                _length = 0;
                ResetCalculator(); // the caret may have moved
                if (msg != NativeMethods.WM_RBUTTONDOWN) {
                    _rightClickPending = false;
                } else if (IsRightDoubleClick(Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam))) {
                    ThreadPool.QueueUserWorkItem(static state => ((TextExpander)state!).RightDoubleClicked?.Invoke(), this);
                }
            }
        }
        return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    /// <summary>Two right presses within Windows' double-click time and distance.</summary>
    private bool IsRightDoubleClick(NativeMethods.MSLLHOOKSTRUCT click) {
        bool isDouble = _rightClickPending
            && unchecked(click.time - _rightClickTime) <= NativeMethods.GetDoubleClickTime()
            && Math.Abs(click.pt.x - _rightClickAt.x) <= NativeMethods.GetSystemMetrics(NativeMethods.SM_CXDOUBLECLK)
            && Math.Abs(click.pt.y - _rightClickAt.y) <= NativeMethods.GetSystemMetrics(NativeMethods.SM_CYDOUBLECLK);
        _rightClickPending = !isDouble; // a third press starts over
        _rightClickTime = click.time;
        _rightClickAt = click.pt;
        return isDouble;
    }

    /// <summary>Returns true when the key event should be swallowed.</summary>
    private bool HandleKey(IntPtr wParam, IntPtr lParam) {
        var kbd = Marshal.PtrToStructure<NativeMethods.KBDLLHOOKSTRUCT>(lParam);
        bool injected = (kbd.flags & NativeMethods.LLKHF_INJECTED) != 0;
        uint msg = (uint)wParam.ToInt64();
        uint vk = kbd.vkCode;
        bool calculatorEquals = vk == _calculatorEqualsKey && (!injected
            || (vk == NativeMethods.VK_PACKET && kbd.scanCode == '='
                && kbd.dwExtraInfo != NativeMethods.EchoTypeExtraInfo));
        if (msg is NativeMethods.WM_KEYUP or NativeMethods.WM_SYSKEYUP) {
            if (calculatorEquals) {
                _calculatorEqualsKey = null;
                return true;
            }
            if (!injected && vk == NativeMethods.VK_SPACE && _swallowSpaceUp) {
                _swallowSpaceUp = false;
                return true;
            }
            return false;
        }
        if (msg is not (NativeMethods.WM_KEYDOWN or NativeMethods.WM_SYSKEYDOWN)) {
            return false;
        }
        if (calculatorEquals) {
            return true; // Ignore repeats until the equals key is released.
        }
        if (_resetRequested) {
            _resetRequested = false;
            _length = 0;
        }
        IntPtr foreground = NativeMethods.GetForegroundWindow();
        if (foreground != _lastForeground) {
            _lastForeground = foreground;
            _length = 0;
            ResetCalculator();
        }
        if (IsModifier(vk)) {
            return false;
        }
        if (injected) {
            // Windows can deliver text from an on-screen keyboard as Unicode packets.
            if (vk == NativeMethods.VK_PACKET && kbd.dwExtraInfo != NativeMethods.EchoTypeExtraInfo) {
                Interlocked.Increment(ref _inputVersion);
                return RememberCalculatorCharacter((char)kbd.scanCode, vk, foreground);
            } else if (vk != NativeMethods.VK_PACKET) {
                ResetCalculator();
            }
            return false;
        }

        Interlocked.Increment(ref _inputVersion);
        bool ctrl = IsDown(NativeMethods.VK_CONTROL);
        bool alt = IsDown(NativeMethods.VK_MENU);
        bool win = IsDown(NativeMethods.VK_LWIN) || IsDown(NativeMethods.VK_RWIN);
        // Ctrl+Alt together is AltGr (typing); either one alone, or Win, is a shortcut.
        if (win || ctrl != alt) {
            _length = 0;
            _calculator.Clear();
            return false;
        }
        bool shortcutsEnabled = Enabled && _entries.Length > 0;
        if (vk == NativeMethods.VK_SPACE) {
            bool expanded = shortcutsEnabled && !ctrl && TryExpand(foreground);
            _length = 0;
            if (expanded) {
                _calculator.Clear();
            } else {
                _calculator.Append(' ');
            }
            _swallowSpaceUp = expanded;
            return expanded;
        }
        if (vk == NativeMethods.VK_BACK) {
            if (_length > 0) {
                _length--;
            }
            _calculator.Backspace();
            return false;
        }
        return Remember(vk, kbd.scanCode, foreground, ctrl, shortcutsEnabled);
    }

    private bool Remember(uint vk, uint scanCode, IntPtr foreground, bool altGr, bool shortcutsEnabled) {
        uint thread = NativeMethods.GetWindowThreadProcessId(foreground, out _);
        IntPtr layout = NativeMethods.GetKeyboardLayout(thread);
        Array.Clear(_keyState);
        if (IsDown(NativeMethods.VK_SHIFT)) {
            _keyState[NativeMethods.VK_SHIFT] = 0x80;
        }
        if (altGr) {
            _keyState[NativeMethods.VK_CONTROL] = 0x80;
            _keyState[NativeMethods.VK_MENU] = 0x80;
        }
        if ((NativeMethods.GetKeyState((int)NativeMethods.VK_CAPITAL) & 1) != 0) {
            _keyState[NativeMethods.VK_CAPITAL] = 0x01;
        }
        if ((NativeMethods.GetKeyState((int)NativeMethods.VK_NUMLOCK) & 1) != 0) {
            _keyState[NativeMethods.VK_NUMLOCK] = 0x01;
        }
        int count = NativeMethods.ToUnicodeEx(vk, scanCode, _keyState, _chars, _chars.Length,
            NativeMethods.TOUNICODE_NO_STATE_CHANGE, layout);
        if (count < 0) {
            _calculator.Clear();
            return false; // dead key: composes with the next key
        }
        if (count == 0) {
            _length = 0; // arrows, Home, Delete, F-keys… — the caret or text may have changed
            _calculator.Clear();
            return false;
        }
        for (int i = 0; i < count && i < _chars.Length; i++) {
            char c = _chars[i];
            if (RememberCalculatorCharacter(c, count == 1 ? vk : null, foreground)) {
                _length = 0;
                return true;
            }
            if (char.IsControl(c)) {
                _length = 0; // Enter, Tab, Esc
            } else if (shortcutsEnabled) {
                Append(c);
            }
        }
        return false;
    }

    private bool RememberCalculatorCharacter(char character, uint? vk, IntPtr foreground) {
        if (char.IsControl(character)) {
            _calculator.Clear();
            return false;
        }
        if (character == '=' && vk.HasValue && foreground != IntPtr.Zero
            && _calculator.Evaluate() is string result) {
            int version = Volatile.Read(ref _inputVersion);
            IntPtr focus = FocusedControl();
            // Send the equals sign and result together, since Windows can deliver injected
            // characters before the original key has reached the foreground app.
            if (ThreadPool.QueueUserWorkItem(_ => {
                if (NativeMethods.GetForegroundWindow() == foreground && FocusedControl() == focus) {
                    NativeMethods.TypeUnicodeText(Volatile.Read(ref _inputVersion) == version ? "=" + result : "=");
                }
            })) {
                _calculator.Clear();
                _calculatorEqualsKey = vk;
                return true;
            }
        }
        _calculator.Append(character);
        return false;
    }

    private void ResetCalculator() {
        Interlocked.Increment(ref _inputVersion);
        _calculator.Clear();
    }

    private static IntPtr FocusedControl() {
        var info = new NativeMethods.GUITHREADINFO {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.GUITHREADINFO>(),
        };
        return NativeMethods.GetGUIThreadInfo(0, ref info) ? info.hwndFocus : IntPtr.Zero;
    }

    private void Append(char c) {
        if (_length == BufferSize) {
            // Only the end of the word can match; keep the newer half.
            Array.Copy(_buffer, BufferSize / 2, _buffer, 0, BufferSize / 2);
            _length = BufferSize / 2;
        }
        _buffer[_length++] = c;
    }

    private bool TryExpand(IntPtr foreground) {
        if (_length == 0) {
            return false;
        }
        Entry? best = null;
        foreach (var entry in _entries) {
            int len = entry.Trigger.Length;
            if (len > _length || (best != null && len <= best.Trigger.Length)) {
                continue;
            }
            if (!BufferEndsWith(entry.Trigger)) {
                continue;
            }
            // Whole words only: "وع" must not fire at the end of a longer word.
            if (_length > len && char.IsLetterOrDigit(_buffer[_length - len - 1])) {
                continue;
            }
            best = entry;
        }
        if (best == null) {
            return false;
        }
        NativeMethods.GetWindowThreadProcessId(foreground, out uint pid);
        if (pid == (uint)Environment.ProcessId) {
            return false; // our own editor: let the trigger be typed as-is
        }
        // Never send input from inside the callback; the sender thread pastes it.
        return _pending?.TryAdd(best) == true;
    }

    private bool BufferEndsWith(string trigger) {
        int start = _length - trigger.Length;
        for (int i = 0; i < trigger.Length; i++) {
            if (char.ToLowerInvariant(_buffer[start + i]) != trigger[i]) {
                return false;
            }
        }
        return true;
    }

    private void SendLoop(object? state) {
        var pending = (BlockingCollection<Entry>)state!;
        foreach (var entry in pending.GetConsumingEnumerable()) {
            try {
                Send(entry);
            } catch (Exception ex) {
                Log.Write("text-shortcuts: expand failed: " + ex.Message);
            }
        }
    }

    private static void Send(Entry entry) {
        int erase = entry.Trigger.Count(c => !char.IsLowSurrogate(c));
        if (entry.Parts.All(p => p.IsText)) {
            // Preserve the original one-paste behavior for text-only shortcuts. In
            // particular, multiline chat text must not be replayed line by line.
            string text = string.Concat(entry.Parts.Select(p => p.Text.ReplaceLineEndings("\n"))) + " ";
            Paster.ReplaceTypedText(text, erase);
            return;
        }
        Paster.ReplaceTypedContent(entry.Parts, erase);
    }

    private static bool IsDown(uint vk) => (NativeMethods.GetAsyncKeyState((int)vk) & 0x8000) != 0;

    private static bool IsModifier(uint vk) => vk is NativeMethods.VK_SHIFT or NativeMethods.VK_LSHIFT
        or NativeMethods.VK_RSHIFT or NativeMethods.VK_CONTROL or NativeMethods.VK_LCONTROL
        or NativeMethods.VK_RCONTROL or NativeMethods.VK_MENU or NativeMethods.VK_LMENU
        or NativeMethods.VK_RMENU or NativeMethods.VK_LWIN or NativeMethods.VK_RWIN
        or NativeMethods.VK_CAPITAL;

    public void Dispose() => Stop();
}

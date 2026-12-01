using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;
using EchoType.Native;

namespace EchoType.Input;

/// <summary>
/// Clipboard + synthesized Ctrl+V into the focused app (Paster.swift analog).
/// Must be called from the UI (STA) thread — clipboard access and the paste timer
/// both require it.
/// </summary>
internal static class Paster {

    // Chromium and Electron may read a pasted clipboard image on a later event-loop
    // turn. Do not replace the clipboard with the next image immediately.
    private const int RichPartPasteDelayMs = 500;

    internal enum Outcome { Pasted, CopiedToClipboard }

    internal readonly struct DeliverResult {
        public Outcome Outcome { get; }
        /// <summary>
        /// True when the user had switched away and was left on that window
        /// (background paste, or focus handed back after Ctrl+V).
        /// </summary>
        public bool KeptUserFocus { get; }

        public DeliverResult(Outcome outcome, bool keptUserFocus = false) {
            Outcome = outcome;
            KeptUserFocus = keptUserFocus;
        }

        public static DeliverResult Copied() => new(Outcome.CopiedToClipboard);
        public static DeliverResult Pasted(bool keptUserFocus) => new(Outcome.Pasted, keptUserFocus);
    }

    /// <summary>Puts text on the clipboard without pasting. Used to keep a spoken
    /// transcript if a model reply never arrives.</summary>
    public static void Copy(string text) => CopyToClipboard(text);

    /// <summary>
    /// Replaces a just-typed trigger with <paramref name="text"/> using one input batch.
    /// The complete expansion is placed on the clipboard and pasted in one operation, so
    /// multiline shortcuts are not replayed line by line as keyboard input.
    /// </summary>
    public static void ReplaceTypedText(string text, int charactersToErase) {
        CopyToClipboard(text);

        EraseAndPaste(charactersToErase);
        Log.Write("text-shortcuts: erased a " + charactersToErase + "-char trigger and pasted "
            + text.Length + " chars");
    }

    /// <summary>
    /// Replaces a typed trigger with ordered text and image parts. Each part is pasted
    /// separately because the Windows clipboard has no mixed format accepted consistently
    /// by native editors, browsers and Electron apps. The short pause lets the target read
    /// one clipboard payload before it is replaced by the next one.
    /// </summary>
    public static void ReplaceTypedContent(IReadOnlyList<TextShortcutPart> parts, int charactersToErase) {
        var usable = parts.Where(p => p is not null && p.HasContent).ToList();
        bool first = true;
        bool lastPastedWasText = false;
        int pasted = 0;
        foreach (var part in usable) {
            if (!first) {
                Thread.Sleep(RichPartPasteDelayMs);
            }
            if (!PutShortcutPartOnClipboard(part)) {
                continue;
            }
            if (first) {
                EraseAndPaste(charactersToErase);
                first = false;
            } else {
                SynthesizeCtrlV();
            }
            lastPastedWasText = part.IsText;
            pasted++;
        }

        if (first) {
            return; // every image was invalid; leave the typed trigger untouched
        }

        // When the final item is an image, leave its PNG on the clipboard. Replacing it
        // immediately with a space can invalidate lazy clipboard reads in Chromium.
        // A final text item still gets the swallowed activation space restored.
        if (lastPastedWasText) {
            Thread.Sleep(RichPartPasteDelayMs);
            CopyToClipboard(" ");
            SynthesizeCtrlV();
        }
        Log.Write("text-shortcuts: erased a " + charactersToErase + "-char trigger and pasted "
            + pasted + " ordered content part(s)");
    }

    private static void EraseAndPaste(int charactersToErase) {

        var inputs = new List<NativeMethods.INPUT>(charactersToErase * 2 + 8);
        LogHeldKeyReleases(NativeMethods.AppendHeldKeyReleases(inputs));
        for (int i = 0; i < charactersToErase; i++) {
            inputs.Add(KeyInput(NativeMethods.VK_BACK));
            inputs.Add(KeyInput(NativeMethods.VK_BACK, NativeMethods.KEYEVENTF_KEYUP));
        }
        inputs.Add(KeyInput(NativeMethods.VK_CONTROL));
        inputs.Add(KeyInput(NativeMethods.VK_V));
        inputs.Add(KeyInput(NativeMethods.VK_V, NativeMethods.KEYEVENTF_KEYUP));
        inputs.Add(KeyInput(NativeMethods.VK_CONTROL, NativeMethods.KEYEVENTF_KEYUP));

        uint sent = NativeMethods.SendInput(
            (uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>());
        if (sent != inputs.Count) {
            Log.Write("text-shortcuts: SendInput sent " + sent + "/" + inputs.Count);
        }
    }

    /// <summary>
    /// Puts <paramref name="text"/> on the clipboard after a short delay so a
    /// Ctrl+V already in flight can still read whatever we just pasted. Qt and
    /// Electron apps often read the clipboard on the next event-loop tick.
    /// </summary>
    public static void CopyLater(string text, int delayMs = 1000) {
        if (string.IsNullOrEmpty(text)) {
            return;
        }
        var timer = new System.Windows.Forms.Timer { Interval = Math.Max(delayMs, 200) };
        timer.Tick += (_, _) => {
            try {
                CopyToClipboard(text);
                Log.Write("clipboard: copied transcript after paste (" + text.Length + " chars)");
            } catch (Exception ex) {
                Log.Write("clipboard: delayed transcript copy failed: " + ex.Message);
            } finally {
                timer.Stop();
                timer.Dispose();
            }
        };
        timer.Start();
    }

    public static DeliverResult Deliver(
        string text,
        bool keepTranscriptOnClipboard,
        bool pressEnterAfterPaste,
        PasteTarget? target = null) {

        PasteTarget? resume = CaptureResume(target);

        if (target != null
            && resume != null
            && !pressEnterAfterPaste
            && target.AcceptsBackgroundPaste) {
            string? saved = keepTranscriptOnClipboard ? null : TryGetClipboardText();
            CopyToClipboard(text);
            if (target.TryBackgroundPaste()) {
                if (keepTranscriptOnClipboard) {
                    Thread.Sleep(80);
                } else {
                    RestoreClipboardLater(saved, text);
                }
                return DeliverResult.Pasted(keptUserFocus: true);
            }
        }

        if (target != null) {
            if (!target.Restore()) {
                CopyToClipboard(text);
                return DeliverResult.Copied();
            }
            // Give the restored app a beat to accept input after a desktop/window switch.
            Thread.Sleep(80);
        } else if (!HasTextTarget()) {
            // Nowhere sensible to paste — always leave the transcript on the clipboard.
            CopyToClipboard(text);
            return DeliverResult.Copied();
        }

        if (keepTranscriptOnClipboard) {
            CopyToClipboard(text);
            SynthesizeCtrlV();
            // Let the target read the clipboard before the caller replaces it.
            Thread.Sleep(80);
        } else {
            string? saved = TryGetClipboardText();
            CopyToClipboard(text);
            SynthesizeCtrlV();
            RestoreClipboardLater(saved, text);
        }
        if (pressEnterAfterPaste) {
            // Electron targets (VS Code, the Claude Code panel/terminal) apply a long
            // paste asynchronously; an Enter that lands mid-paste is dropped or folded
            // into the pasted text, so wait longer the more text there is.
            PressEnter(Math.Clamp(120 + text.Length / 4, 120, 600));
        }

        return HandBackFocus(resume);
    }

    /// <summary>
    /// Puts an image on the clipboard and pastes it into the captured target.
    /// The image stays on the clipboard so the user can paste it again.
    /// </summary>
    public static DeliverResult DeliverImage(
        Image image,
        bool pressEnterAfterPaste,
        PasteTarget? target = null) {

        PasteTarget? resume = CaptureResume(target);

        // Native Win32 edit controls accept WM_PASTE without foreground activation.
        // This works for bitmap clipboard formats as well as text and avoids a desktop
        // switch entirely when the target supports it.
        if (target != null
            && resume != null
            && !pressEnterAfterPaste
            && target.AcceptsBackgroundPaste) {
            CopyImageToClipboard(image);
            if (target.TryBackgroundPaste()) {
                return DeliverResult.Pasted(keptUserFocus: true);
            }
        }

        if (target != null) {
            if (!target.Restore()) {
                CopyImageToClipboard(image);
                return DeliverResult.Copied();
            }
            Thread.Sleep(80);
        } else if (!HasTextTarget()) {
            CopyImageToClipboard(image);
            return DeliverResult.Copied();
        }

        CopyImageToClipboard(image);
        SynthesizeCtrlV();
        if (pressEnterAfterPaste) {
            PressEnter(120);
        }

        return HandBackFocus(resume);
    }

    /// <summary>
    /// Waits for the paste to settle, then submits with Enter. Any key the user is still
    /// holding (a modifier from the hotkey, the Windows key…) is released in the same
    /// SendInput batch, so the Enter cannot arrive as Shift/Ctrl+Enter or Win+Enter.
    /// </summary>
    private static void PressEnter(int delayMs) {
        Thread.Sleep(delayMs);
        SynthesizeEnter();
        Log.Write("paste: sent Enter after " + delayMs + "ms");
    }

    private static PasteTarget? CaptureResume(PasteTarget? target) =>
        target == null ? null : PasteTarget.CaptureForegroundExcept(target);

    /// <summary>
    /// After Ctrl+V, put the user back on the window they were reading. Windows
    /// cannot send keystrokes to a background Chromium/Qt field, so this is a
    /// brief steal-and-restore rather than a true background paste.
    /// </summary>
    private static DeliverResult HandBackFocus(PasteTarget? resume) {
        if (resume == null) {
            return DeliverResult.Pasted(keptUserFocus: false);
        }
        Thread.Sleep(80);
        resume.Restore(required: false);
        return DeliverResult.Pasted(keptUserFocus: true);
    }

    /// <summary>Pastes, then restores whatever was previously on the clipboard
    /// (unless the paste itself replaced our text) — mac pasteRestoringClipboard parity.</summary>
    private static void RestoreClipboardLater(string? saved, string text) {
        var timer = new System.Windows.Forms.Timer { Interval = 1000 };
        timer.Tick += (_, _) => {
            try {
                if (TryGetClipboardText() == text && saved is not null) {
                    CopyToClipboard(saved);
                }
            } finally {
                timer.Stop();
                timer.Dispose();
            }
        };
        timer.Start();
    }

    /// <summary>
    /// MVP focus heuristic (the macOS version's AX probe equivalent is deferred):
    /// paste into anything except our own windows and known non-text shell surfaces.
    /// The macOS app's bias is to paste rather than lose the transcript, and that is
    /// preserved here.
    /// </summary>
    internal static bool LooksLikeTextTarget(IntPtr hwnd) {
        if (hwnd == IntPtr.Zero) {
            return true; // unknown focus — paste rather than lose it
        }
        NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == (uint)Environment.ProcessId) {
            return false; // our own windows (hidden webview / login)
        }

        var className = new StringBuilder(256);
        NativeMethods.GetClassNameW(hwnd, className, 256);
        switch (className.ToString()) {
            case "Progman":           // desktop
            case "WorkerW":           // desktop (alternate host)
            case "Shell_TrayWnd":     // taskbar
            case "CabinetWClass":     // Explorer file window
            case "ExploreWClass":
                return false;
            default:
                return true;          // terminals, Telegram, VS Code, browsers, ...
        }
    }

    private static bool HasTextTarget() => LooksLikeTextTarget(NativeMethods.GetForegroundWindow());

    private static void SynthesizeCtrlV() {
        var extra = NativeMethods.EchoTypeExtraInfo;
        // Held keys (a held Win/Shift/Alt would turn the paste into Win+Ctrl+V…) and the
        // Ctrl+V go out in ONE SendInput batch: SendInput never interleaves user input
        // (auto-repeat) inside a batch.
        var inputs = new List<NativeMethods.INPUT>(8);
        LogHeldKeyReleases(NativeMethods.AppendHeldKeyReleases(inputs));
        inputs.Add(new NativeMethods.INPUT {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = (ushort)NativeMethods.VK_CONTROL, dwExtraInfo = extra } },
        });
        inputs.Add(new NativeMethods.INPUT {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = (ushort)NativeMethods.VK_V, dwExtraInfo = extra } },
        });
        inputs.Add(new NativeMethods.INPUT {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = (ushort)NativeMethods.VK_V, dwFlags = NativeMethods.KEYEVENTF_KEYUP, dwExtraInfo = extra } },
        });
        inputs.Add(new NativeMethods.INPUT {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT { wVk = (ushort)NativeMethods.VK_CONTROL, dwFlags = NativeMethods.KEYEVENTF_KEYUP, dwExtraInfo = extra } },
        });
        NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>());
    }

    private static NativeMethods.INPUT KeyInput(uint vk, uint flags = 0) => new() {
        type = NativeMethods.INPUT_KEYBOARD,
        U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT {
            wVk = (ushort)vk,
            dwFlags = flags,
            dwExtraInfo = NativeMethods.EchoTypeExtraInfo,
        } },
    };

    private static void SynthesizeEnter() {
        var extra = NativeMethods.EchoTypeExtraInfo;
        // Held keys and the Enter go out in ONE SendInput batch (see SynthesizeCtrlV).
        ushort scan = (ushort)NativeMethods.MapVirtualKeyW(NativeMethods.VK_RETURN, NativeMethods.MAPVK_VK_TO_VSC);
        var inputs = new List<NativeMethods.INPUT>(4);
        LogHeldKeyReleases(NativeMethods.AppendHeldKeyReleases(inputs));
        inputs.Add(new NativeMethods.INPUT {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT {
                wVk = (ushort)NativeMethods.VK_RETURN,
                wScan = scan,
                dwExtraInfo = extra,
            } },
        });
        inputs.Add(new NativeMethods.INPUT {
            type = NativeMethods.INPUT_KEYBOARD,
            U = new NativeMethods.InputUnion { ki = new NativeMethods.KEYBDINPUT {
                wVk = (ushort)NativeMethods.VK_RETURN,
                wScan = scan,
                dwFlags = NativeMethods.KEYEVENTF_KEYUP,
                dwExtraInfo = extra,
            } },
        });
        NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf<NativeMethods.INPUT>());
    }

    /// <summary>Logs the keys a paste batch released, e.g. "0x5B, 0xA2".</summary>
    private static void LogHeldKeyReleases(List<uint> released) {
        if (released.Count > 0) {
            Log.Write("paste: released held keys " + string.Join(", ",
                released.Select(vk => "0x" + vk.ToString("X2"))));
        }
    }

    private static string? TryGetClipboardText() {
        try {
            return Clipboard.ContainsText() ? Clipboard.GetText() : null;
        } catch (Exception) {
            return null;
        }
    }

    private static void CopyImageToClipboard(Image image) {
        using var png = new MemoryStream();
        image.Save(png, ImageFormat.Png);
        CopyPngToClipboard(png.ToArray(), image);
    }

    /// <summary>
    /// Publishes both a native bitmap and the registered PNG clipboard format. The PNG
    /// value must be a Stream: passing byte[] makes Windows Forms serialize the CLR array,
    /// so Chromium sees an image/png item whose bytes are not actually a PNG.
    /// </summary>
    private static void CopyPngToClipboard(byte[] pngBytes, Image bitmap) {
        using var png = new MemoryStream(pngBytes, writable: false);
        var data = new DataObject();
        data.SetImage(bitmap);
        data.SetData("PNG", false, png);
        for (int attempt = 0; ; attempt++) {
            try {
                png.Position = 0;
                Clipboard.SetDataObject(data, true);
                Log.Write("clipboard: copied valid PNG image (" + pngBytes.Length + " bytes)");
                return;
            } catch (ExternalException) when (attempt < 4) {
                Thread.Sleep(50);
            }
        }
    }

    private static bool PutShortcutPartOnClipboard(TextShortcutPart part) {
        if (part.IsText) {
            CopyToClipboard(part.Text.ReplaceLineEndings("\n"));
            return true;
        }
        if (part.ImageData is not { Length: > 0 } bytes) {
            return false;
        }
        try {
            using var stream = new MemoryStream(bytes, writable: false);
            using var source = Image.FromStream(stream);
            // The bitmap supplies CF_DIB for native apps; Chromium receives the original,
            // already validated PNG bytes through the registered PNG format.
            using var image = new Bitmap(source);
            CopyPngToClipboard(bytes, image);
            return true;
        } catch (Exception ex) {
            Log.Write("text-shortcuts: skipped invalid image " + part.FileName + " (" + ex.Message + ")");
            return false;
        }
    }

    private static void CopyToClipboard(string text) {
        // The clipboard is a shared resource; another app can hold it open briefly.
        for (int attempt = 0; ; attempt++) {
            try {
                Clipboard.SetText(text);
                return;
            } catch (ExternalException) when (attempt < 4) {
                Thread.Sleep(50);
            }
        }
    }
}

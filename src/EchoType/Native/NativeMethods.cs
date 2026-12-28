using System.Runtime.InteropServices;
using System.Text;

namespace EchoType.Native;

/// <summary>All P/Invoke surface in one place.</summary>
internal static partial class NativeMethods {

    // ---- Low-level keyboard hook (CGEventTap analog) ----

    public const int WH_KEYBOARD_LL = 13;
    public const uint WM_KEYDOWN = 0x0100;
    public const uint WM_KEYUP = 0x0101;
    public const uint WM_SYSKEYDOWN = 0x0104;
    public const uint WM_SYSKEYUP = 0x0105;
    public const uint LLKHF_EXTENDED = 0x01;
    public const uint LLKHF_INJECTED = 0x10;

    [StructLayout(LayoutKind.Sequential)]
    public struct KBDLLHOOKSTRUCT {
        public uint vkCode;
        public uint scanCode;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr SetWindowsHookExW(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll")]
    public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr GetModuleHandleW(string? lpModuleName);

    // ---- Input synthesis ----

    public const uint VK_SHIFT = 0x10;
    public const uint VK_CONTROL = 0x11;
    public const uint VK_MENU = 0x12;
    public const uint VK_V = 0x56;
    public const uint VK_C = 0x43;
    public const uint VK_RETURN = 0x0D;
    public const uint VK_ESCAPE = 0x1B;
    public const uint VK_TAB = 0x09;
    public const uint VK_LSHIFT = 0xA0;
    public const uint VK_RSHIFT = 0xA1;
    public const uint VK_LCONTROL = 0xA2;
    public const uint VK_RCONTROL = 0xA3;
    public const uint VK_LMENU = 0xA4;
    public const uint VK_RMENU = 0xA5;
    public const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
    public const uint KEYEVENTF_KEYUP = 0x0002;
    public const uint MAPVK_VK_TO_VSC = 0;
    public const int INPUT_KEYBOARD = 1;

    /// <summary>Marks SendInput events we injected so the LL hook never treats them as the hotkey.</summary>
    public static readonly IntPtr EchoTypeExtraInfo = new(unchecked((int)0xEC070001));

    [StructLayout(LayoutKind.Sequential)]
    public struct INPUT {
        public uint type;
        public InputUnion U;
    }

    [StructLayout(LayoutKind.Explicit)]
    public struct InputUnion {
        [FieldOffset(0)] public MOUSEINPUT mi;
        [FieldOffset(0)] public KEYBDINPUT ki;
        [FieldOffset(0)] public HARDWAREINPUT hi;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct KEYBDINPUT {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MOUSEINPUT {
        public int dx;
        public int dy;
        public uint mouseData;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct HARDWAREINPUT {
        public uint uMsg;
        public uint wParamL;
        public uint wParamH;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    public static void TypeUnicodeText(string text) {
        var inputs = new INPUT[text.Length * 2];
        for (int i = 0; i < inputs.Length; i++) {
            inputs[i].type = INPUT_KEYBOARD;
            inputs[i].U.ki = new KEYBDINPUT {
                wScan = text[i / 2],
                dwFlags = KEYEVENTF_UNICODE | (i % 2 == 0 ? 0 : KEYEVENTF_KEYUP),
                dwExtraInfo = EchoTypeExtraInfo,
            };
        }
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    [DllImport("user32.dll")]
    public static extern uint MapVirtualKeyW(uint uCode, uint uMapType);

    /// <summary>
    /// Injects KEYUP for a swallowed modifier so other apps cannot be left with
    /// Control/Alt/Shift stuck down. Must not be called from the hook callback.
    /// </summary>
    public static void ReleaseStuckModifiers(uint hotkeyVk) {
        uint[] vks = hotkeyVk switch {
            VK_CONTROL or VK_LCONTROL or VK_RCONTROL => [VK_RCONTROL, VK_LCONTROL, VK_CONTROL],
            VK_MENU or VK_LMENU or VK_RMENU => [VK_RMENU, VK_LMENU, VK_MENU],
            VK_SHIFT or VK_LSHIFT or VK_RSHIFT => [VK_RSHIFT, VK_LSHIFT, VK_SHIFT],
            _ => [hotkeyVk],
        };
        var inputs = new INPUT[vks.Length];
        for (int i = 0; i < vks.Length; i++) {
            uint vk = vks[i];
            bool extended = vk is VK_RCONTROL or VK_RMENU;
            inputs[i].type = INPUT_KEYBOARD;
            inputs[i].U.ki = new KEYBDINPUT {
                wVk = (ushort)vk,
                wScan = (ushort)MapVirtualKeyW(vk, MAPVK_VK_TO_VSC),
                dwFlags = KEYEVENTF_KEYUP | (extended ? KEYEVENTF_EXTENDEDKEY : 0),
                dwExtraInfo = EchoTypeExtraInfo,
            };
        }
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    public const uint VK_LWIN = 0x5B;
    public const uint VK_RWIN = 0x5C;

    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int vKey);

    // ---- Text shortcuts (typed-character tracking) ----

    public const int WH_MOUSE_LL = 14;
    public const uint WM_LBUTTONDOWN = 0x0201;
    public const uint WM_RBUTTONDOWN = 0x0204;
    public const uint WM_MBUTTONDOWN = 0x0207;
    public const uint VK_BACK = 0x08;
    public const uint VK_SPACE = 0x20;
    public const uint VK_CAPITAL = 0x14;
    public const uint VK_NUMLOCK = 0x90;
    public const uint VK_PACKET = 0xE7;
    public const uint KEYEVENTF_UNICODE = 0x0004;
    /// <summary>ToUnicodeEx flag (Windows 10 1607+): translate without touching dead-key state.</summary>
    public const uint TOUNICODE_NO_STATE_CHANGE = 0x0004;

    public const int SM_CXDOUBLECLK = 36;
    public const int SM_CYDOUBLECLK = 37;

    [DllImport("user32.dll")]
    public static extern int GetSystemMetrics(int nIndex);

    [StructLayout(LayoutKind.Sequential)]
    public struct MSLLHOOKSTRUCT {
        public POINT pt;
        public uint mouseData;
        public uint flags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true, EntryPoint = "SetWindowsHookExW")]
    public static extern IntPtr SetWindowsHookExMouse(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

    public const uint WM_QUIT = 0x0012;

    [StructLayout(LayoutKind.Sequential)]
    public struct MSG {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public int ptX;
        public int ptY;
    }

    [DllImport("user32.dll")]
    public static extern int GetMessageW(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool PostThreadMessageW(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern short GetKeyState(int nVirtKey);

    [DllImport("user32.dll")]
    public static extern IntPtr GetKeyboardLayout(uint idThread);

    // CharSet.Unicode is required: the default (Ansi) marshals the char[] as a 1-byte buffer,
    // which Windows overruns with UTF-16 (heap corruption) and Arabic arrives as '?'.
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int ToUnicodeEx(
        uint wVirtKey, uint wScanCode, byte[] lpKeyState,
        [Out] char[] pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

    /// <summary>True while Ctrl, Shift, Alt or Win is physically down.</summary>
    public static bool AnyModifierDown() {
        foreach (uint vk in new[] { VK_CONTROL, VK_SHIFT, VK_MENU, VK_LWIN, VK_RWIN }) {
            if ((GetAsyncKeyState((int)vk) & 0x8000) != 0) {
                return true;
            }
        }
        return false;
    }

    /// <summary>Unassigned VK used as a harmless mask after releasing Win/Alt, so the
    /// release does not open the Start menu or activate a menu bar.</summary>
    public const uint VK_MASK = 0xE8;

    /// <summary>Keys whose scan code needs KEYEVENTF_EXTENDEDKEY to be recognized.</summary>
    private static bool IsExtendedKey(uint vk) =>
        vk is 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 // PgUp…Down arrows
            or 0x2D or 0x2E                                               // Insert, Delete
            or 0x5B or 0x5C                                               // LWin, RWin
            or 0x6F or 0xA3 or 0xA5;                                      // Num/, RCtrl, RAlt

    /// <summary>
    /// Appends to <paramref name="inputs"/> the INPUTs that release every keyboard key
    /// currently held down (mouse buttons excepted), so a synthesized Ctrl+V or Enter sent
    /// in the SAME SendInput batch cannot combine with keys the user is still holding
    /// (Win+Ctrl+V, Shift+Enter…). SendInput guarantees no user input (auto-repeat) lands
    /// inside one batch. The keys are not re-pressed; the target app keeps them.
    /// Returns the released virtual keys for logging.
    /// </summary>
    public static List<uint> AppendHeldKeyReleases(List<INPUT> inputs) {
        var released = new List<uint>();
        for (uint vk = 0x08; vk <= 0xFE; vk++) {
            // Mouse buttons (0x01–0x06, loop starts at 0x08), generic Shift/Ctrl/Menu
            // duplicates of the L/R keys, and VK_PACKET/our mask VK.
            if (vk is 0x10 or 0x11 or 0x12 or 0xE7 or 0xE8) {
                continue;
            }
            if ((GetAsyncKeyState((int)vk) & 0x8000) == 0) {
                continue;
            }
            released.Add(vk);
            inputs.Add(new INPUT {
                type = INPUT_KEYBOARD,
                U = new InputUnion { ki = new KEYBDINPUT {
                    wVk = (ushort)vk,
                    wScan = (ushort)MapVirtualKeyW(vk, MAPVK_VK_TO_VSC),
                    dwFlags = KEYEVENTF_KEYUP | (IsExtendedKey(vk) ? KEYEVENTF_EXTENDEDKEY : 0),
                    dwExtraInfo = EchoTypeExtraInfo,
                } },
            });
        }
        if (released.Count == 0) {
            return released;
        }
        // Releasing Win or Alt alone would open the Start menu / focus the menu bar:
        // sneak an unassigned key in so the release is treated as part of a combo.
        if (released.Exists(vk => vk is VK_LWIN or VK_RWIN or VK_LMENU or VK_RMENU)) {
            foreach (bool up in new[] { false, true }) {
                inputs.Add(new INPUT {
                    type = INPUT_KEYBOARD,
                    U = new InputUnion { ki = new KEYBDINPUT {
                        wVk = (ushort)VK_MASK,
                        dwFlags = up ? KEYEVENTF_KEYUP : 0,
                        dwExtraInfo = EchoTypeExtraInfo,
                    } },
                });
            }
        }
        return released;
    }

    // ---- Foreground window inspection / restore ----

    public const int SW_SHOW = 5;
    public const int SW_RESTORE = 9;
    public const uint GA_ROOT = 2;
    public const uint SPI_GETFOREGROUNDLOCKTIMEOUT = 0x2000;
    public const uint SPI_SETFOREGROUNDLOCKTIMEOUT = 0x2001;
    public const uint SPIF_SENDCHANGE = 0x0002;
    public const uint LSFW_UNLOCK = 2;
    public const int ASFW_ANY = -1;
    public static readonly IntPtr HWND_TOPMOST = new(-1);
    public static readonly IntPtr HWND_NOTOPMOST = new(-2);
    public const uint SWP_NOSIZE = 0x0001;
    public const uint SWP_NOMOVE = 0x0002;
    public const uint SWP_NOZORDER = 0x0004;
    public const uint SWP_NOACTIVATE = 0x0010;
    public const uint SWP_FRAMECHANGED = 0x0020;
    public const uint SWP_SHOWWINDOW = 0x0040;

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct GUITHREADINFO {
        public uint cbSize;
        public uint flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool BringWindowToTop(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr SetFocus(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr hWnd, uint gaFlags);

    [DllImport("user32.dll")]
    public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("user32.dll")]
    public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [DllImport("user32.dll")]
    public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int dwProcessId);

    [DllImport("user32.dll")]
    public static extern bool LockSetForegroundWindow(uint uLockCode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, ref uint pvParam, uint fWinIni);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern bool SystemParametersInfoW(uint uiAction, uint uiParam, IntPtr pvParam, uint fWinIni);

    [DllImport("kernel32.dll")]
    public static extern uint GetCurrentThreadId();

    [DllImport("user32.dll")]
    public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetClassNameW(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern int GetWindowTextW(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

    public const int WM_GETTEXT = 0x000D;
    public const int WM_GETTEXTLENGTH = 0x000E;
    public const int WM_COPY = 0x0301;
    public const int WM_PASTE = 0x0302;
    public const int EM_GETSEL = 0x00B0;

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageW(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr SendMessageW(IntPtr hWnd, int msg, IntPtr wParam, StringBuilder lParam);

    public const int WM_NCLBUTTONDOWN = 0x00A1;

    [DllImport("user32.dll")]
    public static extern bool ReleaseCapture();

    [DllImport("user32.dll")]
    public static extern uint GetClipboardSequenceNumber();

    /// <summary>
    /// Brief Alt down/up so Windows grants SetForegroundWindow rights to a
    /// background tray process. Marked with EchoTypeExtraInfo so the LL hook
    /// ignores it.
    /// </summary>
    public static void PulseAlt() {
        ushort scan = (ushort)MapVirtualKeyW(VK_MENU, MAPVK_VK_TO_VSC);
        var inputs = new INPUT[2];
        inputs[0].type = INPUT_KEYBOARD;
        inputs[0].U.ki = new KEYBDINPUT {
            wVk = (ushort)VK_MENU,
            wScan = scan,
            dwFlags = KEYEVENTF_EXTENDEDKEY,
            dwExtraInfo = EchoTypeExtraInfo,
        };
        inputs[1].type = INPUT_KEYBOARD;
        inputs[1].U.ki = new KEYBDINPUT {
            wVk = (ushort)VK_MENU,
            wScan = scan,
            dwFlags = KEYEVENTF_EXTENDEDKEY | KEYEVENTF_KEYUP,
            dwExtraInfo = EchoTypeExtraInfo,
        };
        SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<INPUT>());
    }

    // ---- Window extended styles (hidden vs login mode) ----

    public const int GWL_EXSTYLE = -20;
    public const long WS_EX_NOACTIVATE = 0x08000000;
    public const long WS_EX_TOOLWINDOW = 0x00000080;
    public const long WS_EX_TOPMOST = 0x00000008;
    public const long WS_EX_LAYERED = 0x00080000;

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    public static extern long GetWindowLongPtrW(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    public static extern long SetWindowLongPtrW(IntPtr hWnd, int nIndex, long dwNewLong);

    // ---- GDI / layered windows (custom HUD) ----

    public const int ULW_ALPHA = 0x00000002;
    public const byte AC_SRC_OVER = 0x00;
    public const byte AC_SRC_ALPHA = 0x01;
    public const int DIB_RGB_COLORS = 0;
    public const int BI_RGB = 0;
    public const int WM_NCCALCSIZE = 0x0083;
    public const int WM_NCHITTEST = 0x0084;
    public const int HTTRANSPARENT = -1;
    public const int HTCLIENT = 1;
    public const int WM_MOUSEACTIVATE = 0x0021;
    public const int MA_NOACTIVATE = 3;
    public const int HTCAPTION = 2;
    public const int HTLEFT = 10;
    public const int HTRIGHT = 11;
    public const int HTTOP = 12;
    public const int HTTOPLEFT = 13;
    public const int HTTOPRIGHT = 14;
    public const int HTBOTTOM = 15;
    public const int HTBOTTOMLEFT = 16;
    public const int HTBOTTOMRIGHT = 17;
    public const int WS_THICKFRAME = 0x00040000;
    public const int CS_DROPSHADOW = 0x00020000;
    public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWA_BORDER_COLOR = 34;
    public const int WM_MOUSEWHEEL = 0x020A;
    public const int DWMWA_CAPTION_COLOR = 35;
    public const int DWMWA_TEXT_COLOR = 36;

    /// <summary>Whether "Animation effects" is on in Windows' accessibility settings.</summary>
    public const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    public static extern int SetWindowTheme(IntPtr hWnd, string? subAppName, string? subIdList);
    public const int DWMWCP_ROUND = 2;

    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int dwAttribute, ref int pvAttribute, int cbAttribute);

    [StructLayout(LayoutKind.Sequential)]
    public struct POINT {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SIZE {
        public int cx;
        public int cy;
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BLENDFUNCTION {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFOHEADER {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct BITMAPINFO {
        public BITMAPINFOHEADER bmiHeader;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(
        IntPtr hWnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
        IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

    [DllImport("user32.dll")]
    public static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdi);

    [DllImport("gdi32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("gdi32.dll")]
    public static extern IntPtr CreateDIBSection(
        IntPtr hdc, ref BITMAPINFO pbmi, int iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

    [DllImport("user32.dll")]
    public static extern bool DestroyIcon(IntPtr hIcon);

    public const uint ES_CONTINUOUS = 0x80000000;
    public const uint ES_SYSTEM_REQUIRED = 0x00000001;

    [DllImport("kernel32.dll")]
    public static extern uint SetThreadExecutionState(uint esFlags);

    /// <summary>Windows double-click interval in milliseconds (typically 500).</summary>
    [DllImport("user32.dll")]
    public static extern uint GetDoubleClickTime();
}

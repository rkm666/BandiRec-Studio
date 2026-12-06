using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace BandiRec
{
    // =========================================================================
    // 1. NATIVE WINDOWS APIs
    // =========================================================================
    public static class NativeMethods
    {
        [DllImport("user32.dll")]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
        public const uint WDA_NONE = 0x00000000;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x00000011;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int x;
            public int y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct CURSORINFO
        {
            public int cbSize;
            public int flags;
            public IntPtr hCursor;
            public POINT ptScreenPos;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ICONINFO
        {
            public bool fIcon;
            public int xHotspot;
            public int yHotspot;
            public IntPtr hbmMask;
            public IntPtr hbmColor;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorInfo(out CURSORINFO pci);

        [DllImport("user32.dll")]
        public static extern bool GetIconInfo(IntPtr hIcon, out ICONINFO piconinfo);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll")]
        public static extern bool DrawIconEx(IntPtr hdc, int xLeft, int yTop, IntPtr hIcon, int cxWidth, int cyWidth, int istepIfAniCur, IntPtr hbrFlickerFreeDraw, int diFlags);
        public const int DI_NORMAL = 0x0003;

        [DllImport("gdi32.dll")]
        public static extern bool BitBlt(IntPtr hdcDest, int nXDest, int nYDest, int nWidth, int nHeight,
            IntPtr hdcSrc, int nXSrc, int nYSrc, int dwRop);

        [DllImport("gdi32.dll")]
        public static extern bool StretchBlt(IntPtr hdcDest, int nXOriginDest, int nYOriginDest, int nWidthDest, int nHeightDest,
            IntPtr hdcSrc, int nXOriginSrc, int nYOriginSrc, int nWidthSrc, int nHeightSrc, int dwRop);

        [DllImport("gdi32.dll")]
        public static extern int SetStretchBltMode(IntPtr hdc, int iStretchMode);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        public const int SRCCOPY = 0x00CC0020;
        public const int COLORONCOLOR = 3;

        // Window Enumeration & Bounds for Window Capture Mode
        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        public static Rectangle GetAccurateWindowBounds(IntPtr hWnd)
        {
            RECT r;
            if (DwmGetWindowAttribute(hWnd, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf(typeof(RECT))) != 0)
            {
                if (!GetWindowRect(hWnd, out r)) return Rectangle.Empty;
            }
            int w = r.Right - r.Left;
            int h = r.Bottom - r.Top;
            if (w % 2 != 0) w--;
            if (h % 2 != 0) h--;
            return (w > 40 && h > 40) ? new Rectangle(r.Left, r.Top, w, h) : Rectangle.Empty;
        }

        public static List<KeyValuePair<IntPtr, string>> GetCapturableWindows(IntPtr ignoreHandle)
        {
            List<KeyValuePair<IntPtr, string>> list = new List<KeyValuePair<IntPtr, string>>();
            EnumWindows((hWnd, lParam) =>
            {
                if (hWnd == ignoreHandle || !IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;
                int len = GetWindowTextLength(hWnd);
                if (len <= 0) return true;
                StringBuilder sb = new StringBuilder(len + 1);
                GetWindowText(hWnd, sb, sb.Capacity);
                string title = sb.ToString().Trim();
                if (string.IsNullOrEmpty(title) || title == "Program Manager" || title == "Settings") return true;
                Rectangle b = GetAccurateWindowBounds(hWnd);
                if (b.Width >= 120 && b.Height >= 80)
                    list.Add(new KeyValuePair<IntPtr, string>(hWnd, title));
                return true;
            }, IntPtr.Zero);
            return list;
        }

        public const int CURSOR_SHOWING = 0x00000001;
        public const int VK_LBUTTON = 0x01;
        public const int VK_RBUTTON = 0x02;

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int Msg, int wParam, int lParam);

        // Webcam capture via avicap32.dll
        [DllImport("avicap32.dll", EntryPoint = "capCreateCaptureWindowA")]
        public static extern IntPtr capCreateCaptureWindowA(
            string lpszWindowName, int dwStyle, int x, int y, int nWidth, int nHeight, IntPtr hWndParent, int nID);

        public const int WM_CAP_START = 0x0400;
        public const int WM_CAP_DRIVER_CONNECT = WM_CAP_START + 10;
        public const int WM_CAP_DRIVER_DISCONNECT = WM_CAP_START + 11;
        public const int WM_CAP_EDIT_COPY = WM_CAP_START + 30;
        public const int WM_CAP_SET_PREVIEW = WM_CAP_START + 50;
        public const int WM_CAP_SET_PREVIEWRATE = WM_CAP_START + 52;
        public const int WM_CAP_SET_SCALE = WM_CAP_START + 53;
        public const int WM_CAP_GRAB_FRAME_NOSTOP = WM_CAP_START + 61;

        // Microphone Audio Recording via winmm.dll (waveIn)
        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEFORMATEX
        {
            public ushort wFormatTag;
            public ushort nChannels;
            public uint nSamplesPerSec;
            public uint nAvgBytesPerSec;
            public ushort nBlockAlign;
            public ushort wBitsPerSample;
            public ushort cbSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEHDR
        {
            public IntPtr lpData;
            public uint dwBufferLength;
            public uint dwBytesRecorded;
            public IntPtr dwUser;
            public uint dwFlags;
            public uint dwLoops;
            public IntPtr lpNext;
            public IntPtr reserved;
        }

        public delegate void WaveInProc(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2);

        [DllImport("winmm.dll")]
        public static extern int waveInOpen(out IntPtr phwi, int uDeviceID, ref WAVEFORMATEX pwfx, WaveInProc dwCallback, IntPtr dwInstance, int fdwOpen);

        [DllImport("winmm.dll")]
        public static extern int waveInPrepareHeader(IntPtr hwi, IntPtr pwh, int cbwh);

        [DllImport("winmm.dll")]
        public static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr pwh, int cbwh);

        [DllImport("winmm.dll")]
        public static extern int waveInAddBuffer(IntPtr hwi, IntPtr pwh, int cbwh);

        [DllImport("winmm.dll")]
        public static extern int waveInStart(IntPtr hwi);

        [DllImport("winmm.dll")]
        public static extern int waveInStop(IntPtr hwi);

        [DllImport("winmm.dll")]
        public static extern int waveInReset(IntPtr hwi);

        [DllImport("winmm.dll")]
        public static extern int waveInClose(IntPtr hwi);

        [DllImport("winmm.dll")]
        public static extern int waveInGetNumDevs();

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct WAVEINCAPS
        {
            public ushort wMid;
            public ushort wPid;
            public uint vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
            public uint dwFormats;
            public ushort wChannels;
            public ushort wReserved1;
        }

        [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
        public static extern int waveInGetDevCapsW(UIntPtr uDeviceID, ref WAVEINCAPS pwic, int cbwic);

        public const int CALLBACK_FUNCTION = 0x00030000;
        public const uint WIM_DATA = 0x3C0;

        // Global Low-Level Hooks
        public delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
        public delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        public struct MSLLHOOKSTRUCT
        {
            public POINT pt;
            public uint mouseData;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll")]
        public static extern int ToUnicodeEx(
            uint wVirtKey,
            uint wScanCode,
            byte[] lpKeyState,
            [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff,
            int cchBuff,
            uint wFlags,
            IntPtr dwhkl);

        [DllImport("user32.dll")]
        public static extern bool GetKeyboardState(byte[] lpKeyState);

        [DllImport("user32.dll")]
        public static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, IntPtr lpdwProcessId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
        public static extern int RegisterWindowMessage(string lpString);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hWnd, int Msg, IntPtr wParam, IntPtr lParam);

        public const int HWND_BROADCAST = 0xffff;
        public const int SW_RESTORE = 9;
        public static readonly int WM_SHOWME = RegisterWindowMessage("WM_SHOWME_BANDIREC_2026");

        public const int WH_KEYBOARD_LL = 13;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
    }

    // =========================================================================
    // 1.5. GLOBAL KEY CAST ENGINE (Accurate multi-layout / Turkish support)
    // =========================================================================
    public static class KeyCastEngine
    {
        private static IntPtr _hookId = IntPtr.Zero;
        private static NativeMethods.LowLevelKeyboardProc _proc;
        private static readonly object _lock = new object();

        public static string CurrentDisplayText = "";
        public static DateTime LastPressTime = DateTime.MinValue;
        public static bool IsCombo = false;
        public static volatile bool Enabled = true;
        public static event Action<string, bool> KeyPressed;

        public static void Start()
        {
            if (_hookId != IntPtr.Zero) return;
            try
            {
                _proc = HookCallback;
                IntPtr hMod = NativeMethods.GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName);
                if (hMod == IntPtr.Zero) hMod = NativeMethods.GetModuleHandle(null);
                _hookId = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _proc, hMod, 0);
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        public static void Stop()
        {
            if (_hookId != IntPtr.Zero)
            {
                try { NativeMethods.UnhookWindowsHookEx(_hookId); } catch (Exception logEx) { AppLog.Error(logEx); }
                _hookId = IntPtr.Zero;
            }
        }

        private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && Enabled)
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN)
                {
                    try
                    {
                        NativeMethods.KBDLLHOOKSTRUCT kbd = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                        ProcessKey(kbd.vkCode, kbd.scanCode);
                    }
                    catch (Exception logEx) { AppLog.Error(logEx); }
                }
            }
            return NativeMethods.CallNextHookEx(_hookId, nCode, wParam, lParam);
        }

        private static void ProcessKey(uint vk, uint scanCode)
        {
            // Ignore standalone modifier keydowns
            if (vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x5B || vk == 0x5C ||
                vk == 0xA0 || vk == 0xA1 || vk == 0xA2 || vk == 0xA3 || vk == 0xA4 || vk == 0xA5)
                return;

            // Accurate AltGr handling: In Turkish layout, Right Alt (0xA5) sends VK_RMENU + VK_LCONTROL.
            bool isAltGr = (NativeMethods.GetAsyncKeyState(0xA5) & 0x8000) != 0;
            bool ctrl = !isAltGr && ((NativeMethods.GetAsyncKeyState(0x11) & 0x8000) != 0); // VK_CONTROL
            bool alt = !isAltGr && ((NativeMethods.GetAsyncKeyState(0x12) & 0x8000) != 0);  // VK_MENU
            bool shift = (NativeMethods.GetAsyncKeyState(0x10) & 0x8000) != 0;             // VK_SHIFT
            bool win = (NativeMethods.GetAsyncKeyState(0x5B) & 0x8000) != 0 || (NativeMethods.GetAsyncKeyState(0x5C) & 0x8000) != 0;

            string specialLabel = GetSpecialKeyLabel(vk);

            lock (_lock)
            {
                // CASE 1: Action & Navigation keys (Enter, Esc, Tab, Space, Backspace, Arrows, F1-F12)
                if (!string.IsNullOrEmpty(specialLabel))
                {
                    bool hasMod = ctrl || alt || win || (shift && vk != 0x20);
                    if (hasMod)
                    {
                        List<string> parts = new List<string>();
                        if (ctrl) parts.Add("Ctrl");
                        if (alt) parts.Add("Alt");
                        if (shift) parts.Add("Shift");
                        if (win) parts.Add("Win");
                        parts.Add(specialLabel);

                        CurrentDisplayText = string.Join(" + ", parts.ToArray());
                        IsCombo = true;
                    }
                    else
                    {
                        if (vk == 0x08) // Backspace: remove last character if typing
                        {
                            if (!IsCombo && CurrentDisplayText.Length > 1)
                            {
                                CurrentDisplayText = CurrentDisplayText.Substring(0, CurrentDisplayText.Length - 1);
                                IsCombo = false;
                            }
                            else
                            {
                                CurrentDisplayText = "Backspace";
                                IsCombo = true;
                            }
                        }
                        else if (vk == 0x20) // Space
                        {
                            double gap = (DateTime.UtcNow - LastPressTime).TotalMilliseconds;
                            if (gap < 850 && !IsCombo && CurrentDisplayText.Length < 18)
                            {
                                CurrentDisplayText += " ";
                                IsCombo = false;
                            }
                            else
                            {
                                CurrentDisplayText = "Space";
                                IsCombo = true;
                            }
                        }
                        else
                        {
                            CurrentDisplayText = specialLabel;
                            IsCombo = true;
                        }
                    }
                    LastPressTime = DateTime.UtcNow;
                }
                else
                {
                    // CASE 2: Shortcuts (Ctrl / Alt / Win + Character Key)
                    if (ctrl || alt || win)
                    {
                        string charLabel = GetShortcutKeyLabel(vk, scanCode);
                        if (!string.IsNullOrEmpty(charLabel))
                        {
                            List<string> parts = new List<string>();
                            if (ctrl) parts.Add("Ctrl");
                            if (alt) parts.Add("Alt");
                            if (shift) parts.Add("Shift");
                            if (win) parts.Add("Win");
                            parts.Add(charLabel);

                            CurrentDisplayText = string.Join(" + ", parts.ToArray());
                            IsCombo = true;
                            LastPressTime = DateTime.UtcNow;
                        }
                    }
                    else
                    {
                        // CASE 3: Normal Typing (Turkish letters, punctuation, digits, AltGr symbols like @, {, }, [, ])
                        string typed = ResolveTypedCharacter(vk, scanCode, shift, isAltGr);
                        if (!string.IsNullOrEmpty(typed))
                        {
                            double gap = (DateTime.UtcNow - LastPressTime).TotalMilliseconds;
                            if (gap < 850 && !IsCombo && CurrentDisplayText.Length < 18)
                            {
                                CurrentDisplayText += typed;
                            }
                            else
                            {
                                CurrentDisplayText = typed;
                            }
                            IsCombo = false;
                            LastPressTime = DateTime.UtcNow;
                        }
                    }
                }

                if (KeyPressed != null)
                {
                    try { KeyPressed(CurrentDisplayText, IsCombo); } catch (Exception logEx) { AppLog.Error(logEx); }
                }
            }
        }

        private static string GetSpecialKeyLabel(uint vk)
        {
            switch (vk)
            {
                case 0x08: return "Backspace";
                case 0x09: return "Tab";
                case 0x0D: return "Enter";
                case 0x1B: return "Esc";
                case 0x20: return "Space";
                case 0x21: return "Page Up";
                case 0x22: return "Page Down";
                case 0x23: return "End";
                case 0x24: return "Home";
                case 0x25: return "←";
                case 0x26: return "↑";
                case 0x27: return "→";
                case 0x28: return "↓";
                case 0x2C: return "PrtSc";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x14: return "Caps Lock";
                case 0x90: return "Num Lock";
                case 0x91: return "Scroll Lock";
                default:
                    if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x70 + 1);
                    if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
                    if (vk == 0x6A) return "Num *";
                    if (vk == 0x6B) return "Num +";
                    if (vk == 0x6D) return "Num -";
                    if (vk == 0x6E) return "Num .";
                    if (vk == 0x6F) return "Num /";
                    return null;
            }
        }

        private static string GetShortcutKeyLabel(uint vk, uint scanCode)
        {
            if (vk >= 0x41 && vk <= 0x5A) return ((char)vk).ToString(); // A-Z
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString(); // 0-9

            IntPtr hkl = GetActiveKeyboardLayout();
            byte[] state = new byte[256];
            StringBuilder sb = new StringBuilder(8);
            int ret = NativeMethods.ToUnicodeEx(vk, scanCode, state, sb, sb.Capacity, 0, hkl);
            if (ret > 0 && sb.Length > 0)
            {
                return sb.ToString().ToUpper();
            }

            return ((Keys)vk).ToString();
        }

        private static string ResolveTypedCharacter(uint vk, uint scanCode, bool shift, bool isAltGr)
        {
            try
            {
                byte[] keyState = new byte[256];
                NativeMethods.GetKeyboardState(keyState);

                if (shift) keyState[0x10] = 0x80; else keyState[0x10] = 0;
                if (isAltGr)
                {
                    keyState[0x11] = 0x80; // Ctrl
                    keyState[0x12] = 0x80; // Alt
                }
                else
                {
                    keyState[0x11] = 0;
                    keyState[0x12] = 0;
                }

                IntPtr hkl = GetActiveKeyboardLayout();
                StringBuilder sb = new StringBuilder(16);
                int ret = NativeMethods.ToUnicodeEx(vk, scanCode, keyState, sb, sb.Capacity, 0, hkl);

                if (ret > 0 && sb.Length > 0)
                {
                    return sb.ToString();
                }
                else if (ret < 0)
                {
                    // Dead key flush
                    StringBuilder sbDead = new StringBuilder(16);
                    NativeMethods.ToUnicodeEx(vk, scanCode, keyState, sbDead, sbDead.Capacity, 0, hkl);
                    sb = new StringBuilder(16);
                    NativeMethods.ToUnicodeEx(0x20, 0, keyState, sb, sb.Capacity, 0, hkl);
                    return sb.Length > 0 ? sb.ToString() : "^";
                }
            }
            catch (Exception logEx) { AppLog.Error(logEx); }

            if (vk >= 0x41 && vk <= 0x5A)
            {
                char c = (char)vk;
                return shift ? c.ToString() : char.ToLower(c).ToString();
            }
            if (vk >= 0x30 && vk <= 0x39) return ((char)vk).ToString();

            return null;
        }

        private static IntPtr GetActiveKeyboardLayout()
        {
            IntPtr hkl = IntPtr.Zero;
            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg != IntPtr.Zero)
                {
                    uint tid = NativeMethods.GetWindowThreadProcessId(fg, IntPtr.Zero);
                    hkl = NativeMethods.GetKeyboardLayout(tid);
                }
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
            if (hkl == IntPtr.Zero)
            {
                try { hkl = NativeMethods.GetKeyboardLayout(0); } catch (Exception logEx) { AppLog.Error(logEx); }
            }
            return hkl;
        }
    }

    // =========================================================================
    // 1.6. HARDWARE SCREEN MAGNIFICATION ENGINE (Full-screen DWM zoom with mouse tracking & wheel zoom)
    // =========================================================================
    public static class ScreenZoomEngine
    {
        [DllImport("Magnification.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern bool MagInitialize();

        [DllImport("Magnification.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern bool MagUninitialize();

        [DllImport("Magnification.dll", CallingConvention = CallingConvention.StdCall)]
        public static extern bool MagSetFullscreenTransform(float magLevel, int xOffset, int yOffset);

        private const int WH_MOUSE_LL = 14;
        private const int WM_MOUSEWHEEL = 0x020A;
        private const int WM_MBUTTONDOWN = 0x0207;

        private static IntPtr _mouseHook = IntPtr.Zero;
        private static NativeMethods.LowLevelMouseProc _mouseProc;
        public static event Action<float> ZoomLevelChanged;

        private static bool _initialized = false;
        private static bool _isZoomed = false;
        private static float _currentLevel = 1.0f;
        private static float _targetLevel = 1.0f;
        private static System.Windows.Forms.Timer _panTimer;

        public static bool IsZoomed { get { return _isZoomed; } }
        public static float CurrentLevel { get { return _currentLevel; } }

        public static void Initialize()
        {
            if (!_initialized)
            {
                try
                {
                    _initialized = MagInitialize();
                }
                catch (Exception logEx) { AppLog.Error(logEx); }
            }
        }

        public static void Toggle(float targetLevel)
        {
            if (_isZoomed)
                ZoomOut();
            else
                ZoomIn(targetLevel);
        }

        public static void ZoomIn(float targetLevel)
        {
            Initialize();
            if (!_initialized) return;

            _isZoomed = true;
            // Target level defaults to 1.0f (starts with ZERO snap)
            _targetLevel = Math.Max(1.0f, targetLevel);
            _currentLevel = 1.0f;

            InstallMouseHook();

            if (_panTimer == null)
            {
                _panTimer = new System.Windows.Forms.Timer { Interval = 16 }; // 60 FPS
                _panTimer.Tick += OnPanTimerTick;
            }
            _panTimer.Start();
        }

        public static void ZoomOut()
        {
            _isZoomed = false;
            _targetLevel = 1.0f;
            UninstallMouseHook();
            // Let the timer smoothly interpolate back to 1.0f before stopping
            if (_panTimer != null && !_panTimer.Enabled)
                _panTimer.Start();
        }

        private static void InstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero) return;
            try
            {
                _mouseProc = MouseHookCallback;
                IntPtr hMod = NativeMethods.GetModuleHandle(Process.GetCurrentProcess().MainModule.ModuleName);
                if (hMod == IntPtr.Zero) hMod = NativeMethods.GetModuleHandle(null);
                _mouseHook = NativeMethods.SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, hMod, 0);
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        private static void UninstallMouseHook()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                try { NativeMethods.UnhookWindowsHookEx(_mouseHook); } catch (Exception logEx) { AppLog.Error(logEx); }
                _mouseHook = IntPtr.Zero;
            }
        }

        private static IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _isZoomed)
            {
                int msg = wParam.ToInt32();
                if (msg == WM_MOUSEWHEEL)
                {
                    NativeMethods.MSLLHOOKSTRUCT hs = (NativeMethods.MSLLHOOKSTRUCT)Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                    short delta = (short)((hs.mouseData >> 16) & 0xFFFF);
                    if (delta > 0)
                    {
                        // Wheel UP -> Zoom IN smoothly in 0.10x increments
                        _targetLevel = Math.Min(4.0f, _targetLevel + 0.10f);
                        if (ZoomLevelChanged != null) ZoomLevelChanged(_targetLevel);
                    }
                    else if (delta < 0)
                    {
                        // Wheel DOWN -> Zoom OUT smoothly in 0.10x increments
                        _targetLevel = Math.Max(1.0f, _targetLevel - 0.10f);
                        if (ZoomLevelChanged != null) ZoomLevelChanged(_targetLevel);
                    }
                    return (IntPtr)1; // Consume event to prevent background scrolling while zooming
                }
                else if (msg == WM_MBUTTONDOWN)
                {
                    // Middle button click -> Smoothly turn off zoom
                    ZoomOut();
                    if (ZoomLevelChanged != null) ZoomLevelChanged(1.0f);
                    return (IntPtr)1;
                }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private static void OnPanTimerTick(object sender, EventArgs e)
        {
            if (!_initialized) return;

            // Ultra-gentle 0.07f zoom lerp factor: zero sudden snapping!
            if (Math.Abs(_targetLevel - _currentLevel) > 0.003f)
            {
                _currentLevel += (_targetLevel - _currentLevel) * 0.07f;
            }
            else
            {
                _currentLevel = _targetLevel;
            }

            // If zoomed out and returned to 1.0f smoothly: stop timer and reset fullscreen transform
            if (!_isZoomed && Math.Abs(_currentLevel - 1.0f) < 0.005f)
            {
                _currentLevel = 1.0f;
                _targetLevel = 1.0f;
                if (_panTimer != null) _panTimer.Stop();
                try { MagSetFullscreenTransform(1.0f, 0, 0); } catch (Exception logEx) { AppLog.Error(logEx); }
                return;
            }

            Rectangle scr = Screen.PrimaryScreen.Bounds;
            Point cur = Cursor.Position;

            float relX = cur.X - scr.Left;
            float relY = cur.Y - scr.Top;
            if (relX < 0) relX = 0;
            if (relY < 0) relY = 0;
            if (relX > scr.Width) relX = scr.Width;
            if (relY > scr.Height) relY = scr.Height;

            // Perfect cursor-centered offset invariant: (cur.X - finalX) * _currentLevel == cur.X (ZERO offset/sapma!)
            float ratio = 1f - (1f / _currentLevel);
            int finalX = scr.Left + (int)Math.Round(relX * ratio);
            int finalY = scr.Top + (int)Math.Round(relY * ratio);

            int viewW = (int)(scr.Width / _currentLevel);
            int viewH = (int)(scr.Height / _currentLevel);
            int maxX = scr.Left + (scr.Width - viewW);
            int maxY = scr.Top + (scr.Height - viewH);

            if (finalX < scr.Left) finalX = scr.Left;
            if (finalY < scr.Top) finalY = scr.Top;
            if (finalX > maxX) finalX = maxX;
            if (finalY > maxY) finalY = maxY;

            try
            {
                MagSetFullscreenTransform(_currentLevel, finalX, finalY);
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        public static void Shutdown()
        {
            UninstallMouseHook();
            if (_panTimer != null)
            {
                _panTimer.Stop();
                _panTimer.Dispose();
                _panTimer = null;
            }
            if (_initialized)
            {
                try
                {
                    MagSetFullscreenTransform(1.0f, 0, 0);
                    MagUninitialize();
                }
                catch (Exception logEx) { AppLog.Error(logEx); }
                _initialized = false;
            }
            _isZoomed = false;
        }
    }

    // =========================================================================
    // 2. CRYSTAL-CLEAR 44.1kHz STEREO WASAPI LOOPBACK + MICROPHONE MIXER ENGINE
    //    Uses proper FIFO ring queues and exact linear resampling — zero dropped packets!
    // =========================================================================
    public class DualAudioEngine : IDisposable
    {
        public const int TargetSampleRate = 44100;
        public const int TargetChannels = 2; // Stereo 16-bit PCM

        public volatile bool MicEnabled = true;
        public volatile bool DesktopEnabled = true;
        public volatile float MicGain = 1.0f;     // 0.0 to 2.0 (0% - 200%)
        public volatile float DesktopGain = 1.0f; // 0.0 to 2.0 (0% - 200%)
        public volatile bool IsPaused = false;
        public volatile bool IsRecordingToStream = false;

        public volatile float MicLevel = 0f;
        public volatile float DesktopLevel = 0f;

        // Real-time audio chunk callback (invoked every 20ms with 44.1kHz Stereo 16-bit PCM = 3528 bytes)
        public Action<byte[], long, long> OnAudioChunkReady;
        private long _audioSamplesSent = 0;

        private IntPtr _hWaveIn = IntPtr.Zero;
        private NativeMethods.WaveInProc _micCallback;
        private volatile bool _micStopping = false;
        private readonly object _micLock = new object();

        /// <summary>waveIn cihaz kimliği; -1 = Windows varsayılan mikrofonu.</summary>
        public int MicDeviceId { get; private set; }

        public DualAudioEngine() : this(-1) { }

        public DualAudioEngine(int micDeviceId)
        {
            MicDeviceId = micDeviceId;
        }

        /// <summary>Takılı mikrofonların adları (liste sırası = cihaz kimliği).</summary>
        public static List<string> GetMicDeviceNames()
        {
            List<string> names = new List<string>();
            try
            {
                int n = NativeMethods.waveInGetNumDevs();
                for (int i = 0; i < n; i++)
                {
                    NativeMethods.WAVEINCAPS caps = new NativeMethods.WAVEINCAPS();
                    int r = NativeMethods.waveInGetDevCapsW((UIntPtr)(uint)i, ref caps, Marshal.SizeOf(typeof(NativeMethods.WAVEINCAPS)));
                    names.Add(r == 0 && !string.IsNullOrEmpty(caps.szPname) ? caps.szPname : ("Mikrofon " + (i + 1)));
                }
            }
            catch (Exception ex) { AppLog.Error(ex); }
            return names;
        }

        /// <summary>Mikrofonu değiştirir ve yeniden açar.</summary>
        public void SetMicDevice(int deviceId)
        {
            lock (_micLock)
            {
                if (deviceId == MicDeviceId && _hWaveIn != IntPtr.Zero) return;
                MicDeviceId = deviceId;
                StopMicrophoneWaveIn();
                if (_running) StartMicrophoneWaveIn();
                AppLog.Info("Mikrofon cihazı: " + (deviceId < 0 ? "Windows varsayılanı" : deviceId.ToString()) + (_hWaveIn == IntPtr.Zero ? " (açılamadı)" : ""));
            }
        }

        private void StopMicrophoneWaveIn()
        {
            if (_hWaveIn == IntPtr.Zero) return;
            _micStopping = true;
            try
            {
                NativeMethods.waveInStop(_hWaveIn);
                NativeMethods.waveInReset(_hWaveIn);
                foreach (IntPtr hdrPtr in _headers)
                {
                    NativeMethods.waveInUnprepareHeader(_hWaveIn, hdrPtr, Marshal.SizeOf(typeof(NativeMethods.WAVEHDR)));
                    Marshal.FreeHGlobal(hdrPtr);
                }
                foreach (IntPtr buf in _buffers) Marshal.FreeHGlobal(buf);
                _headers.Clear();
                _buffers.Clear();
                NativeMethods.waveInClose(_hWaveIn);
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
            _hWaveIn = IntPtr.Zero;
            MicLevel = 0f;
            _micStopping = false;
        }
        private List<IntPtr> _headers = new List<IntPtr>();
        private List<IntPtr> _buffers = new List<IntPtr>();

        private Thread _desktopLoopbackThread;
        private Thread _mixerThread;
        private volatile bool _running = false;

        // Thread-safe FIFO sample queues (Stereo interleaved 44.1kHz short samples)
        private readonly Queue<short> _desktopQueue = new Queue<short>(88200);
        private readonly Queue<short> _micQueue = new Queue<short>(88200);
        private readonly object _desktopQueueLock = new object();
        private readonly object _micQueueLock = new object();

        private MemoryStream _recordedAudioStream = new MemoryStream();
        private readonly object _streamLock = new object();

        public void StartMonitoringAndCapture()
        {
            if (_running) return;
            _running = true;

            StartMicrophoneWaveIn();
            StartDesktopWasapiLoopback();
            StartMasterMixerThread();
        }

        public void BeginRecordingBuffer()
        {
            lock (_desktopQueueLock) { _desktopQueue.Clear(); }
            lock (_micQueueLock) { _micQueue.Clear(); }
            lock (_streamLock) { _recordedAudioStream = new MemoryStream(); }
            _audioSamplesSent = 0;
            IsPaused = false;
            IsRecordingToStream = true;
        }

        public byte[] EndRecordingAndGetPcm()
        {
            IsRecordingToStream = false;
            Thread.Sleep(40);
            lock (_streamLock)
            {
                return _recordedAudioStream != null ? _recordedAudioStream.ToArray() : new byte[0];
            }
        }

        // Master 20ms clock mixer: pulls exact 44.1kHz stereo chunks from Desktop & Mic FIFO queues
        private void StartMasterMixerThread()
        {
            _mixerThread = new Thread(() =>
            {
                // 20ms at 44100Hz Stereo = 882 frames = 1764 short samples = 3528 bytes
                const int samplesPerTick = 1764;
                byte[] outBytes = new byte[samplesPerTick * 2];
                Stopwatch sw = Stopwatch.StartNew();
                long nextTickMs = 20;

                while (_running)
                {
                    long now = sw.ElapsedMilliseconds;
                    if (now < nextTickMs)
                    {
                        int sleep = (int)(nextTickMs - now);
                        if (sleep > 1) Thread.Sleep(sleep - 1);
                        continue;
                    }
                    nextTickMs += 20;
                    if (now - nextTickMs > 100) nextTickMs = now + 20;

                    if (!IsRecordingToStream || IsPaused)
                    {
                        // Keep queues trimmed while not recording
                        lock (_desktopQueueLock) { if (_desktopQueue.Count > 8820) _desktopQueue.Clear(); }
                        lock (_micQueueLock) { if (_micQueue.Count > 8820) _micQueue.Clear(); }
                        continue;
                    }

                    short[] deskChunk = new short[samplesPerTick];
                    short[] micChunk = new short[samplesPerTick];

                    lock (_desktopQueueLock)
                    {
                        int avail = Math.Min(samplesPerTick, _desktopQueue.Count);
                        for (int i = 0; i < avail; i++)
                            deskChunk[i] = _desktopQueue.Dequeue();
                        // Prevent latency drift if desktop queue grows too large
                        while (_desktopQueue.Count > samplesPerTick * 8)
                            _desktopQueue.Dequeue();
                    }

                    lock (_micQueueLock)
                    {
                        int avail = Math.Min(samplesPerTick, _micQueue.Count);
                        for (int i = 0; i < avail; i++)
                            micChunk[i] = _micQueue.Dequeue();
                        while (_micQueue.Count > samplesPerTick * 8)
                            _micQueue.Dequeue();
                    }

                    for (int i = 0; i < samplesPerTick; i++)
                    {
                        int mixed = 0;
                        if (DesktopEnabled) mixed += (int)(deskChunk[i] * DesktopGain);
                        if (MicEnabled) mixed += (int)(micChunk[i] * MicGain);

                        if (mixed > 32767) mixed = 32767;
                        else if (mixed < -32768) mixed = -32768;

                        short s = (short)mixed;
                        outBytes[i * 2] = (byte)(s & 0xFF);
                        outBytes[i * 2 + 1] = (byte)((s >> 8) & 0xFF);
                    }

                    Action<byte[], long, long> chunkCallback = OnAudioChunkReady; // tek okuma: arada null'a dönebilir
                    if (chunkCallback != null)
                    {
                        // 882 stereo frames = 200,000 * 100ns (exact 20ms)
                        long framesInChunk = samplesPerTick / TargetChannels;
                        long ts100ns = (_audioSamplesSent * 10000000L) / TargetSampleRate;
                        long dur100ns = (framesInChunk * 10000000L) / TargetSampleRate;
                        _audioSamplesSent += framesInChunk;
                        try { chunkCallback(outBytes, ts100ns, dur100ns); } catch (Exception ex) { AppLog.Error("Ses örneği yazılamadı", ex); }
                    }
                    else
                    {
                        lock (_streamLock)
                        {
                            _recordedAudioStream.Write(outBytes, 0, outBytes.Length);
                        }
                    }
                }
            });
            _mixerThread.IsBackground = true;
            _mixerThread.Priority = ThreadPriority.AboveNormal;
            _mixerThread.Start();
        }

        private void StartMicrophoneWaveIn()
        {
            try
            {
                if (NativeMethods.waveInGetNumDevs() <= 0) return;

                _micCallback = new NativeMethods.WaveInProc(OnMicWaveIn);
                NativeMethods.WAVEFORMATEX fmt = new NativeMethods.WAVEFORMATEX
                {
                    wFormatTag = 1, // PCM
                    nChannels = 1,
                    nSamplesPerSec = TargetSampleRate,
                    wBitsPerSample = 16,
                    nBlockAlign = 2,
                    nAvgBytesPerSec = TargetSampleRate * 2,
                    cbSize = 0
                };

                int res = NativeMethods.waveInOpen(out _hWaveIn, MicDeviceId, ref fmt, _micCallback, IntPtr.Zero, NativeMethods.CALLBACK_FUNCTION);
                if (res != 0 && MicDeviceId >= 0)
                {
                    AppLog.Info("Seçili mikrofon açılamadı (kod " + res + "), Windows varsayılanı deneniyor.");
                    res = NativeMethods.waveInOpen(out _hWaveIn, -1, ref fmt, _micCallback, IntPtr.Zero, NativeMethods.CALLBACK_FUNCTION);
                }
                if (res != 0 || _hWaveIn == IntPtr.Zero) return;

                int bufferSize = 3528; // ~40ms mono at 44100Hz 16-bit
                for (int i = 0; i < 6; i++)
                {
                    IntPtr buf = Marshal.AllocHGlobal(bufferSize);
                    NativeMethods.WAVEHDR hdr = new NativeMethods.WAVEHDR
                    {
                        lpData = buf,
                        dwBufferLength = (uint)bufferSize,
                        dwFlags = 0
                    };
                    IntPtr hdrPtr = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(NativeMethods.WAVEHDR)));
                    Marshal.StructureToPtr(hdr, hdrPtr, false);

                    NativeMethods.waveInPrepareHeader(_hWaveIn, hdrPtr, Marshal.SizeOf(typeof(NativeMethods.WAVEHDR)));
                    NativeMethods.waveInAddBuffer(_hWaveIn, hdrPtr, Marshal.SizeOf(typeof(NativeMethods.WAVEHDR)));

                    _buffers.Add(buf);
                    _headers.Add(hdrPtr);
                }

                NativeMethods.waveInStart(_hWaveIn);
            }
            catch (Exception logEx) { AppLog.Error(logEx); }
        }

        private void OnMicWaveIn(IntPtr hwi, uint uMsg, IntPtr dwInstance, IntPtr dwParam1, IntPtr dwParam2)
        {
            if (uMsg == NativeMethods.WIM_DATA && _running)
            {
                try
                {
                    NativeMethods.WAVEHDR hdr = (NativeMethods.WAVEHDR)Marshal.PtrToStructure(dwParam1, typeof(NativeMethods.WAVEHDR));
                    if (hdr.dwBytesRecorded > 0)
                    {
                        int bytesCount = (int)hdr.dwBytesRecorded;
                        byte[] rawBytes = new byte[bytesCount];
                        Marshal.Copy(hdr.lpData, rawBytes, 0, bytesCount);

                        int sampleCount = bytesCount / 2;
                        int maxMic = 0;

                        if (IsRecordingToStream && !IsPaused && MicEnabled)
                        {
                            lock (_micQueueLock)
                            {
                                for (int i = 0; i < sampleCount; i++)
                                {
                                    short s = BitConverter.ToInt16(rawBytes, i * 2);
                                    int abs = Math.Abs((int)s);
                                    if (abs > maxMic) maxMic = abs;
                                    // Duplicate mono mic into Left & Right stereo channels
                                    _micQueue.Enqueue(s);
                                    _micQueue.Enqueue(s);
                                }
                            }
                        }
                        else
                        {
                            for (int i = 0; i < sampleCount; i++)
                            {
                                short s = BitConverter.ToInt16(rawBytes, i * 2);
                                int abs = Math.Abs((int)s);
                                if (abs > maxMic) maxMic = abs;
                            }
                        }

                        MicLevel = MicEnabled ? Math.Min(1.0f, maxMic / 20000f) : 0f;
                    }

                    if (_running && !_micStopping && _hWaveIn != IntPtr.Zero)
                    {
                        NativeMethods.waveInAddBuffer(_hWaveIn, dwParam1, Marshal.SizeOf(typeof(NativeMethods.WAVEHDR)));
                    }
                }
                catch (Exception logEx) { AppLog.Error(logEx); }
            }
        }

        // =====================================================================
        // WASAPI CoreAudio Loopback (Exact Sample Rate Resampling to 44.1kHz Stereo)
        // =====================================================================
        [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
        private class MMDeviceEnumeratorComObject { }

        [Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDeviceEnumerator
        {
            int EnumAudioEndpoints(int dataFlow, int dwStateMask, out IntPtr ppDevices);
            int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice ppEndpoint);
        }

        [Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMMDevice
        {
            int Activate(ref Guid iid, int dwClsCtx, IntPtr pActivationParams, [MarshalAs(UnmanagedType.IUnknown)] out object ppInterface);
        }

        [Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioMeterInformation
        {
            int GetPeakValue(out float pfPeak);
        }

        [Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioClient
        {
            int Initialize(int ShareMode, int StreamFlags, long hnsBufferDuration, long hnsPeriodicity, IntPtr pFormat, IntPtr AudioSessionGuid);
            int GetBufferSize(out uint pNumBufferFrames);
            int GetStreamLatency(out long phnsLatency);
            int GetCurrentPadding(out uint pNumPaddingFrames);
            int IsFormatSupported(int ShareMode, IntPtr pFormat, out IntPtr ppClosestMatch);
            int GetMixFormat(out IntPtr ppDeviceFormat);
            int GetDevicePeriod(out long phnsDefaultDevicePeriod, out long phnsMinimumDevicePeriod);
            int Start();
            int Stop();
            int Reset();
            int SetEventHandle(IntPtr eventHandle);
            int GetService(ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppv);
        }

        [Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IAudioCaptureClient
        {
            int GetBuffer(out IntPtr ppData, out uint pNumFramesToRead, out uint pdwFlags, out ulong pu64DevicePosition, out ulong pu64QPCPosition);
            int ReleaseBuffer(uint NumFramesRead);
            int GetNextPacketSize(out uint pNumFramesInNextPacket);
        }

        private void StartDesktopWasapiLoopback()
        {
            _desktopLoopbackThread = new Thread(() =>
            {
                IAudioClient audioClient = null;
                IAudioCaptureClient captureClient = null;
                IAudioMeterInformation meterInfo = null;
                int srcRate = 48000;
                int srcChannels = 2;
                int srcBits = 32;
                ushort srcTag = 3; // IEEE float

                try
                {
                    IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)(new MMDeviceEnumeratorComObject());
                    IMMDevice device;
                    if (enumerator.GetDefaultAudioEndpoint(0, 0, out device) == 0 && device != null)
                    {
                        Guid iidMeter = new Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064");
                        object meterObj;
                        if (device.Activate(ref iidMeter, 23, IntPtr.Zero, out meterObj) == 0)
                            meterInfo = meterObj as IAudioMeterInformation;

                        Guid iidAudioClient = new Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2");
                        object clientObj;
                        if (device.Activate(ref iidAudioClient, 23, IntPtr.Zero, out clientObj) == 0)
                        {
                            audioClient = clientObj as IAudioClient;
                            IntPtr mixFormatPtr;
                            if (audioClient != null && audioClient.GetMixFormat(out mixFormatPtr) == 0 && mixFormatPtr != IntPtr.Zero)
                            {
                                NativeMethods.WAVEFORMATEX mixFmt = (NativeMethods.WAVEFORMATEX)Marshal.PtrToStructure(mixFormatPtr, typeof(NativeMethods.WAVEFORMATEX));
                                srcRate = (int)mixFmt.nSamplesPerSec;
                                srcChannels = Math.Max(1, (int)mixFmt.nChannels);
                                srcBits = mixFmt.wBitsPerSample;
                                srcTag = mixFmt.wFormatTag;

                                // AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000
                                if (audioClient.Initialize(0, 0x00020000, 10000000, 0, mixFormatPtr, IntPtr.Zero) == 0)
                                {
                                    Guid iidCapture = new Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317");
                                    object capObj;
                                    if (audioClient.GetService(ref iidCapture, out capObj) == 0)
                                    {
                                        captureClient = capObj as IAudioCaptureClient;
                                        audioClient.Start();
                                    }
                                }
                                Marshal.FreeCoTaskMem(mixFormatPtr);
                            }
                        }
                    }

                    double ratio = (double)srcRate / (double)TargetSampleRate;

                    while (_running)
                    {
                        if (meterInfo != null && DesktopEnabled)
                        {
                            float peak;
                            if (meterInfo.GetPeakValue(out peak) == 0)
                                DesktopLevel = Math.Min(1.0f, peak);
                        }
                        else
                        {
                            DesktopLevel = 0f;
                        }

                        if (captureClient != null)
                        {
                            uint packetSize;
                            while (captureClient.GetNextPacketSize(out packetSize) == 0 && packetSize > 0)
                            {
                                IntPtr dataPtr;
                                uint numFrames;
                                uint flags;
                                ulong devPos, qpcPos;
                                if (captureClient.GetBuffer(out dataPtr, out numFrames, out flags, out devPos, out qpcPos) == 0)
                                {
                                    if (IsRecordingToStream && !IsPaused && DesktopEnabled && numFrames > 0)
                                    {
                                        bool isSilent = (flags & 2) != 0;
                                        int outFrames = (int)Math.Round(numFrames / ratio);

                                        if (isSilent || dataPtr == IntPtr.Zero)
                                        {
                                            lock (_desktopQueueLock)
                                            {
                                                for (int i = 0; i < outFrames * 2; i++)
                                                    _desktopQueue.Enqueue(0);
                                            }
                                        }
                                        else if (srcBits == 32)
                                        {
                                            // 32-bit IEEE float (standard Windows WASAPI mix format, 0xFFFE or 3)
                                            int totalFloats = (int)numFrames * srcChannels;
                                            float[] floatBuf = new float[totalFloats];
                                            Marshal.Copy(dataPtr, floatBuf, 0, totalFloats);

                                            lock (_desktopQueueLock)
                                            {
                                                for (int i = 0; i < outFrames; i++)
                                                {
                                                    double srcPos = i * ratio;
                                                    int idx0 = (int)srcPos;
                                                    if (idx0 >= (int)numFrames) idx0 = (int)numFrames - 1;
                                                    int idx1 = Math.Min(idx0 + 1, (int)numFrames - 1);
                                                    float frac = (float)(srcPos - idx0);

                                                    int off0 = idx0 * srcChannels;
                                                    int off1 = idx1 * srcChannels;

                                                    float fL = floatBuf[off0] + (floatBuf[off1] - floatBuf[off0]) * frac;
                                                    float fR = srcChannels > 1
                                                        ? (floatBuf[off0 + 1] + (floatBuf[off1 + 1] - floatBuf[off0 + 1]) * frac)
                                                        : fL;

                                                    int pcmL = (int)(fL * 32767f);
                                                    int pcmR = (int)(fR * 32767f);
                                                    if (pcmL > 32767) pcmL = 32767; else if (pcmL < -32768) pcmL = -32768;
                                                    if (pcmR > 32767) pcmR = 32767; else if (pcmR < -32768) pcmR = -32768;

                                                    _desktopQueue.Enqueue((short)pcmL);
                                                    _desktopQueue.Enqueue((short)pcmR);
                                                }
                                            }
                                        }
                                        else if (srcBits == 16)
                                        {
                                            int totalShorts = (int)numFrames * srcChannels;
                                            short[] shortBuf = new short[totalShorts];
                                            Marshal.Copy(dataPtr, shortBuf, 0, totalShorts);

                                            lock (_desktopQueueLock)
                                            {
                                                for (int i = 0; i < outFrames; i++)
                                                {
                                                    int idx0 = Math.Min((int)(i * ratio), (int)numFrames - 1);
                                                    short sL = shortBuf[idx0 * srcChannels];
                                                    short sR = srcChannels > 1 ? shortBuf[idx0 * srcChannels + 1] : sL;
                                                    _desktopQueue.Enqueue(sL);
                                                    _desktopQueue.Enqueue(sR);
                                                }
                                            }
                                        }
                                    }
                                    captureClient.ReleaseBuffer(numFrames);
                                }
                                else break;
                            }
                        }

                        Thread.Sleep(8);
                    }
                }
                catch (Exception logEx) { AppLog.Error(logEx); }
                finally
                {
                    try { if (audioClient != null) audioClient.Stop(); } catch (Exception logEx) { AppLog.Error(logEx); }
                }
            });
            _desktopLoopbackThread.IsBackground = true;
            _desktopLoopbackThread.Priority = ThreadPriority.AboveNormal;
            _desktopLoopbackThread.Start();
        }

        public void Dispose()
        {
            _running = false;
            IsRecordingToStream = false;
            lock (_micLock) { StopMicrophoneWaveIn(); }
        }
    }

    // =========================================================================
    // 3. STANDALONE MJPEG + 44.1kHz STEREO PCM AVI WRITER
    // =========================================================================
    public class AviVideoWriter : IDisposable
    {
        private FileStream _fs;
        private BinaryWriter _bw;
        private int _width;
        private int _height;
        private int _fps;
        private bool _hasAudio;

        private long _riffSizePos;
        private long _totalFramesPos;
        private long _vidLengthPos;
        private long _audLengthPos;
        private long _moviListPos;
        private long _moviDataStartPos;

        private struct ChunkEntry
        {
            public uint FourCC;
            public uint Flags;
            public uint Offset;
            public uint Length;
        }

        private List<ChunkEntry> _indexEntries = new List<ChunkEntry>();
        private int _videoFrameCount = 0;

        public AviVideoWriter(string filePath, int width, int height, int fps, bool hasAudio)
        {
            _width = width;
            _height = height;
            _fps = fps;
            _hasAudio = hasAudio;

            _fs = new FileStream(filePath, FileMode.Create, FileAccess.Write, FileShare.Read, 65536);
            _bw = new BinaryWriter(_fs);

            WriteHeaders();
        }

        private void WriteFourCC(string fourCC)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(fourCC);
            _bw.Write(bytes, 0, 4);
        }

        private static uint MakeFourCC(string fourCC)
        {
            byte[] b = Encoding.ASCII.GetBytes(fourCC);
            return (uint)(b[0] | (b[1] << 8) | (b[2] << 16) | (b[3] << 24));
        }

        private void WriteHeaders()
        {
            uint microSecPerFrame = (uint)(1000000 / Math.Max(1, _fps));
            uint streams = _hasAudio ? 2u : 1u;

            WriteFourCC("RIFF");
            _riffSizePos = _fs.Position;
            _bw.Write((uint)0);
            WriteFourCC("AVI ");

            WriteFourCC("LIST");
            long hdrlSizePos = _fs.Position;
            _bw.Write((uint)0);
            long hdrlStart = _fs.Position;
            WriteFourCC("hdrl");

            WriteFourCC("avih");
            _bw.Write((uint)56);
            _bw.Write(microSecPerFrame);
            _bw.Write((uint)10000000);
            _bw.Write((uint)0);
            _bw.Write((uint)0x00000110);
            _totalFramesPos = _fs.Position;
            _bw.Write((uint)0);
            _bw.Write((uint)0);
            _bw.Write(streams);
            _bw.Write((uint)(_width * _height * 3));
            _bw.Write((uint)_width);
            _bw.Write((uint)_height);
            _bw.Write((uint)0);
            _bw.Write((uint)0);
            _bw.Write((uint)0);
            _bw.Write((uint)0);

            // Stream 0: Video
            WriteFourCC("LIST");
            long vidStrlSizePos = _fs.Position;
            _bw.Write((uint)0);
            long vidStrlStart = _fs.Position;
            WriteFourCC("strl");

            WriteFourCC("strh");
            _bw.Write((uint)56);
            WriteFourCC("vids");
            WriteFourCC("MJPG");
            _bw.Write((uint)0);
            _bw.Write((ushort)0);
            _bw.Write((ushort)0);
            _bw.Write((uint)0);
            _bw.Write((uint)1);
            _bw.Write((uint)_fps);
            _bw.Write((uint)0);
            _vidLengthPos = _fs.Position;
            _bw.Write((uint)0);
            _bw.Write((uint)(_width * _height * 3));
            _bw.Write((uint)10000);
            _bw.Write((uint)0);
            _bw.Write((short)0);
            _bw.Write((short)0);
            _bw.Write((short)_width);
            _bw.Write((short)_height);

            WriteFourCC("strf");
            _bw.Write((uint)40);
            _bw.Write((uint)40);
            _bw.Write((int)_width);
            _bw.Write((int)_height);
            _bw.Write((ushort)1);
            _bw.Write((ushort)24);
            WriteFourCC("MJPG");
            _bw.Write((uint)(_width * _height * 3));
            _bw.Write((int)0);
            _bw.Write((int)0);
            _bw.Write((uint)0);
            _bw.Write((uint)0);

            long vidStrlEnd = _fs.Position;
            _fs.Position = vidStrlSizePos;
            _bw.Write((uint)(vidStrlEnd - vidStrlStart));
            _fs.Position = vidStrlEnd;

            // Stream 1: Audio (44100 Hz, 16-bit, Stereo PCM = 4 bytes per frame)
            if (_hasAudio)
            {
                const uint sampleRate = DualAudioEngine.TargetSampleRate;
                const ushort channels = DualAudioEngine.TargetChannels;
                const ushort blockAlign = channels * 2; // 4 bytes
                const uint avgBytesPerSec = sampleRate * blockAlign; // 176400

                WriteFourCC("LIST");
                long audStrlSizePos = _fs.Position;
                _bw.Write((uint)0);
                long audStrlStart = _fs.Position;
                WriteFourCC("strl");

                WriteFourCC("strh");
                _bw.Write((uint)56);
                WriteFourCC("auds");
                _bw.Write((uint)1); // PCM
                _bw.Write((uint)0);
                _bw.Write((ushort)0);
                _bw.Write((ushort)0);
                _bw.Write((uint)0);
                _bw.Write((uint)1); // dwScale
                _bw.Write(sampleRate); // dwRate = 44100
                _bw.Write((uint)0);
                _audLengthPos = _fs.Position;
                _bw.Write((uint)0); // dwLength (number of stereo frames)
                _bw.Write(avgBytesPerSec);
                _bw.Write((uint)0);
                _bw.Write((uint)blockAlign); // dwSampleSize = 4
                _bw.Write((short)0);
                _bw.Write((short)0);
                _bw.Write((short)0);
                _bw.Write((short)0);

                WriteFourCC("strf");
                _bw.Write((uint)18);
                _bw.Write((ushort)1); // PCM
                _bw.Write(channels);  // 2 channels (Stereo)
                _bw.Write(sampleRate);// 44100 Hz
                _bw.Write(avgBytesPerSec); // 176400
                _bw.Write(blockAlign);// 4
                _bw.Write((ushort)16);// 16-bit
                _bw.Write((ushort)0);

                long audStrlEnd = _fs.Position;
                _fs.Position = audStrlSizePos;
                _bw.Write((uint)(audStrlEnd - audStrlStart));
                _fs.Position = audStrlEnd;
            }

            long hdrlEnd = _fs.Position;
            _fs.Position = hdrlSizePos;
            _bw.Write((uint)(hdrlEnd - hdrlStart));
            _fs.Position = hdrlEnd;

            WriteFourCC("LIST");
            _moviListPos = _fs.Position;
            _bw.Write((uint)0);
            _moviDataStartPos = _fs.Position;
            WriteFourCC("movi");
        }

        public byte[] EncodeFrameToJpeg(Bitmap bmp, long jpegQuality)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                ImageCodecInfo jpegEncoder = GetJpegCodec();
                if (jpegEncoder != null)
                {
                    EncoderParameters ep = new EncoderParameters(1);
                    ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, jpegQuality);
                    bmp.Save(ms, jpegEncoder, ep);
                }
                else
                {
                    bmp.Save(ms, ImageFormat.Jpeg);
                }
                return ms.ToArray();
            }
        }

        public void WriteEncodedJpegFrame(byte[] jpegBytes)
        {
            uint chunkOffset = (uint)(_fs.Position - _moviDataStartPos);
            uint chunkLen = (uint)jpegBytes.Length;

            WriteFourCC("00dc");
            _bw.Write(chunkLen);
            _bw.Write(jpegBytes);
            if (chunkLen % 2 != 0) _bw.Write((byte)0);

            _indexEntries.Add(new ChunkEntry
            {
                FourCC = MakeFourCC("00dc"),
                Flags = 0x10,
                Offset = chunkOffset,
                Length = chunkLen
            });

            _videoFrameCount++;
        }

        public void WriteVideoFrame(Bitmap bmp, long jpegQuality)
        {
            byte[] jpegBytes = EncodeFrameToJpeg(bmp, jpegQuality);
            WriteEncodedJpegFrame(jpegBytes);
        }

        public void WriteAudioTrack(byte[] pcmData)
        {
            if (!_hasAudio || pcmData == null || pcmData.Length == 0)
                return;

            // Write audio in neat 176400-byte (1 second) chunks for maximum media player compatibility
            int offset = 0;
            const int chunkSize = 176400;
            while (offset < pcmData.Length)
            {
                int len = Math.Min(chunkSize, pcmData.Length - offset);
                uint chunkOffset = (uint)(_fs.Position - _moviDataStartPos);

                WriteFourCC("01wb");
                _bw.Write((uint)len);
                _bw.Write(pcmData, offset, len);
                if (len % 2 != 0) _bw.Write((byte)0);

                _indexEntries.Add(new ChunkEntry
                {
                    FourCC = MakeFourCC("01wb"),
                    Flags = 0x10,
                    Offset = chunkOffset,
                    Length = (uint)len
                });

                offset += len;
            }

            long curPos = _fs.Position;
            _fs.Position = _audLengthPos;
            _bw.Write((uint)(pcmData.Length / 4)); // 4 bytes per stereo 16-bit frame
            _fs.Position = curPos;
        }

        private static ImageCodecInfo _cachedJpegCodec;
        private static ImageCodecInfo GetJpegCodec()
        {
            if (_cachedJpegCodec != null) return _cachedJpegCodec;
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid)
                {
                    _cachedJpegCodec = codec;
                    return codec;
                }
            }
            return null;
        }

        public void Close()
        {
            if (_fs == null) return;

            long moviEndPos = _fs.Position;
            uint moviSize = (uint)(moviEndPos - _moviDataStartPos);

            WriteFourCC("idx1");
            _bw.Write((uint)(_indexEntries.Count * 16));
            foreach (ChunkEntry entry in _indexEntries)
            {
                _bw.Write(entry.FourCC);
                _bw.Write(entry.Flags);
                _bw.Write(entry.Offset);
                _bw.Write(entry.Length);
            }

            long fileEndPos = _fs.Position;

            _fs.Position = _riffSizePos;
            _bw.Write((uint)(fileEndPos - 8));

            _fs.Position = _totalFramesPos;
            _bw.Write((uint)_videoFrameCount);

            _fs.Position = _vidLengthPos;
            _bw.Write((uint)_videoFrameCount);

            _fs.Position = _moviListPos;
            _bw.Write(moviSize);

            _bw.Flush();
            _bw.Close();
            _fs.Close();
            _fs = null;
        }

        public void Dispose()
        {
            Close();
        }
    }

    // =========================================================================
    // 4. BANDICAM-STYLE RESIZABLE GREEN/RED TARGET REGION FRAME
    // =========================================================================
    public class RegionFrameForm : Form
    {
        public bool IsRecordingState { get; set; }
        private const int BorderThickness = 4;
        private const int TopBarHeight = 32;
        private Point _dragStart;
        private bool _isDragging = false;

        public new event EventHandler RegionChanged;

        public RegionFrameForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.Bounds = new Rectangle(150, 120, 854, 480);
            this.TopMost = true;
            this.ShowInTaskbar = false;
            this.DoubleBuffered = true;
            this.BackColor = Color.Magenta;
            this.TransparencyKey = Color.Magenta;
            this.MinimumSize = new Size(200, 140);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { NativeMethods.SetWindowDisplayAffinity(this.Handle, NativeMethods.WDA_EXCLUDEFROMCAPTURE); } catch (Exception logEx) { AppLog.Error(logEx); }
        }

        public Rectangle GetCaptureRegion()
        {
            Rectangle rect = new Rectangle(
                this.Left + BorderThickness,
                this.Top + TopBarHeight,
                this.Width - (BorderThickness * 2),
                this.Height - TopBarHeight - BorderThickness
            );
            if (rect.Width % 2 != 0) rect.Width--;
            if (rect.Height % 2 != 0) rect.Height--;
            return rect;
        }

        protected override void OnMove(EventArgs e)
        {
            base.OnMove(e);
            if (RegionChanged != null) RegionChanged(this, EventArgs.Empty);
            this.Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (RegionChanged != null) RegionChanged(this, EventArgs.Empty);
            this.Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && e.Y <= TopBarHeight)
            {
                _isDragging = true;
                _dragStart = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging)
            {
                this.Location = new Point(
                    this.Left + (e.X - _dragStart.X),
                    this.Top + (e.Y - _dragStart.Y)
                );
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _isDragging = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.Magenta);

            Color themeColor = IsRecordingState ? Color.FromArgb(229, 57, 70) : Color.FromArgb(34, 197, 94);
            Color darkBar = Color.FromArgb(20, 22, 30);

            using (SolidBrush barBrush = new SolidBrush(darkBar))
                g.FillRectangle(barBrush, 0, 0, this.Width, TopBarHeight);

            using (SolidBrush accentBrush = new SolidBrush(themeColor))
                g.FillRectangle(accentBrush, 0, 0, 6, TopBarHeight);

            Rectangle cap = GetCaptureRegion();
            string statusText = IsRecordingState
                ? string.Format("KAYITTA  •  {0} × {1}", cap.Width, cap.Height)
                : string.Format("BÖLGE SEÇİMİ (Sürükle / Köşeden Boyutlandır)  •  {0} × {1}", cap.Width, cap.Height);

            using (Font f = new Font("Segoe UI", 8.8f, FontStyle.Bold))
            using (SolidBrush textBrush = new SolidBrush(Color.White))
                g.DrawString(statusText, f, textBrush, 14, 7);

            using (Pen borderPen = new Pen(themeColor, BorderThickness))
            {
                g.DrawRectangle(borderPen,
                    BorderThickness / 2,
                    TopBarHeight - (BorderThickness / 2),
                    this.Width - BorderThickness,
                    this.Height - TopBarHeight);
            }

            if (!IsRecordingState)
            {
                using (SolidBrush handleBrush = new SolidBrush(themeColor))
                {
                    int hs = 12;
                    g.FillRectangle(handleBrush, 0, this.Height - hs, hs, hs);
                    g.FillRectangle(handleBrush, this.Width - hs, this.Height - hs, hs, hs);
                    g.FillRectangle(handleBrush, this.Width - hs, 0, hs, hs);
                }
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTLEFT = 10;
            const int HTRIGHT = 11;
            const int HTBOTTOM = 15;
            const int HTBOTTOMLEFT = 16;
            const int HTBOTTOMRIGHT = 17;

            if (m.Msg == WM_NCHITTEST && !IsRecordingState)
            {
                base.WndProc(ref m);
                Point pt = this.PointToClient(Cursor.Position);
                int grip = 14;

                if (pt.X >= this.Width - grip && pt.Y >= this.Height - grip) { m.Result = (IntPtr)HTBOTTOMRIGHT; return; }
                if (pt.X <= grip && pt.Y >= this.Height - grip) { m.Result = (IntPtr)HTBOTTOMLEFT; return; }
                if (pt.X >= this.Width - grip && pt.Y > TopBarHeight) { m.Result = (IntPtr)HTRIGHT; return; }
                if (pt.X <= grip && pt.Y > TopBarHeight) { m.Result = (IntPtr)HTLEFT; return; }
                if (pt.Y >= this.Height - grip) { m.Result = (IntPtr)HTBOTTOM; return; }
                return;
            }
            base.WndProc(ref m);
        }
    }
}

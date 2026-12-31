using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace RimeBar
{
    // Native COM UIAutomationCore bindings (avoids loading WPF's UIAutomationClient / PresentationCore in the resident daemon).
    internal static class NativeUia
    {
        public const int TreeScope_Element = 1;
        public const int TreeScope_Children = 2;
        public const int TreeScope_Descendants = 4;

        public const int UIA_ProcessIdPropertyId = 30002;
        public const int UIA_ControlTypePropertyId = 30003;
        public const int UIA_NamePropertyId = 30005;
        public const int UIA_ClassNamePropertyId = 30012;
        public const int UIA_IsOffscreenPropertyId = 30022;
        public const int UIA_IsTextPatternAvailablePropertyId = 30040;
        public const int UIA_IsValuePatternAvailablePropertyId = 30043;

        public const int UIA_ButtonControlTypeId = 50000;
        public const int UIA_EditControlTypeId = 50004;
        public const int UIA_DocumentControlTypeId = 50030;

        private static readonly Guid CUIAutomationClsid = new Guid("ff48dba4-60ef-4201-aa87-54103eef594e");
        private static readonly object _sync = new object();
        private static IUIAutomation _instance;

        [ComImport, Guid("352ffba8-0973-437c-a61f-f64cafd81df9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IUIAutomationCondition { }

        [ComImport, Guid("b32a92b5-bc25-4078-9c08-d7ee95c48e03"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IUIAutomationCacheRequest
        {
            [PreserveSig] int AddProperty(int propertyId);
            [PreserveSig] int AddPattern(int patternId);
            [PreserveSig] int Clone(out IUIAutomationCacheRequest clonedRequest);
            [PreserveSig] int get_TreeScope(out int scope);
            [PreserveSig] int put_TreeScope(int scope);
        }

        [ComImport, Guid("14314595-b4bc-4055-95f2-58f2e42c9855"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IUIAutomationElementArray
        {
            [PreserveSig] int get_Length(out int length);
            [PreserveSig] int GetElement(int index, out IUIAutomationElement element);
        }

        [ComImport, Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IUIAutomationElement
        {
            [PreserveSig] int SetFocus();
            [PreserveSig] int GetRuntimeId(out IntPtr runtimeId);
            [PreserveSig] int FindFirst(int scope, IUIAutomationCondition condition, out IUIAutomationElement found);
            [PreserveSig] int FindAll(int scope, IUIAutomationCondition condition, out IUIAutomationElementArray found);
            [PreserveSig] int FindFirstBuildCache(int scope, IUIAutomationCondition condition, IUIAutomationCacheRequest cacheRequest, out IUIAutomationElement found);
            [PreserveSig] int FindAllBuildCache(int scope, IUIAutomationCondition condition, IUIAutomationCacheRequest cacheRequest, out IUIAutomationElementArray found);
            [PreserveSig] int BuildUpdatedCache(IUIAutomationCacheRequest cacheRequest, out IUIAutomationElement updatedElement);
            [PreserveSig] int GetCurrentPropertyValue(int propertyId, [MarshalAs(UnmanagedType.Struct)] out object retVal);
            [PreserveSig] int GetCurrentPropertyValueEx(int propertyId, int ignoreDefaultValue, [MarshalAs(UnmanagedType.Struct)] out object retVal);
            [PreserveSig] int GetCachedPropertyValue(int propertyId, [MarshalAs(UnmanagedType.Struct)] out object retVal);
        }

        [ComImport, Guid("30cbe57d-d9d0-452a-ab13-7ac5ac4825ee"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IUIAutomation
        {
            [PreserveSig] int CompareElements(IUIAutomationElement el1, IUIAutomationElement el2, out int areSame);
            [PreserveSig] int CompareRuntimeIds(IntPtr runtimeId1, IntPtr runtimeId2, out int areSame);
            [PreserveSig] int GetRootElement(out IUIAutomationElement root);
            [PreserveSig] int ElementFromHandle(IntPtr hwnd, out IUIAutomationElement element);
            [PreserveSig] int ElementFromPoint(NativeMethods.POINT pt, out IUIAutomationElement element);
            [PreserveSig] int GetFocusedElement(out IUIAutomationElement element);
            [PreserveSig] int GetRootElementBuildCache(IUIAutomationCacheRequest cacheRequest, out IUIAutomationElement root);
            [PreserveSig] int ElementFromHandleBuildCache(IntPtr hwnd, IUIAutomationCacheRequest cacheRequest, out IUIAutomationElement element);
            [PreserveSig] int ElementFromPointBuildCache(NativeMethods.POINT pt, IUIAutomationCacheRequest cacheRequest, out IUIAutomationElement element);
            [PreserveSig] int GetFocusedElementBuildCache(IUIAutomationCacheRequest cacheRequest, out IUIAutomationElement element);
            [PreserveSig] int CreateTreeWalker(IUIAutomationCondition condition, out IntPtr walker);
            [PreserveSig] int get_ControlViewWalker(out IntPtr walker);
            [PreserveSig] int get_ContentViewWalker(out IntPtr walker);
            [PreserveSig] int get_RawViewWalker(out IntPtr walker);
            [PreserveSig] int get_RawViewCondition(out IUIAutomationCondition condition);
            [PreserveSig] int get_ControlViewCondition(out IUIAutomationCondition condition);
            [PreserveSig] int get_ContentViewCondition(out IUIAutomationCondition condition);
            [PreserveSig] int CreateCacheRequest(out IUIAutomationCacheRequest cacheRequest);
            [PreserveSig] int CreateTrueCondition(out IUIAutomationCondition newCondition);
            [PreserveSig] int CreateFalseCondition(out IUIAutomationCondition newCondition);
            [PreserveSig] int CreatePropertyCondition(int propertyId, [MarshalAs(UnmanagedType.Struct)] object value, out IUIAutomationCondition newCondition);
        }

        public static IUIAutomation Get()
        {
            lock (_sync)
            {
                if (_instance == null)
                {
                    Type t = Type.GetTypeFromCLSID(CUIAutomationClsid);
                    if (t != null) _instance = Activator.CreateInstance(t) as IUIAutomation;
                }
                return _instance;
            }
        }

        public static string GetCurrentString(IUIAutomationElement el, int propId)
        {
            if (el == null) return "";
            object val;
            return el.GetCurrentPropertyValue(propId, out val) == 0 ? (val as string ?? "") : "";
        }

        public static bool GetCurrentBool(IUIAutomationElement el, int propId)
        {
            if (el == null) return false;
            object val;
            return el.GetCurrentPropertyValue(propId, out val) == 0 && val is bool && (bool)val;
        }

        public static string GetCachedString(IUIAutomationElement el, int propId)
        {
            if (el == null) return "";
            object val;
            return el.GetCachedPropertyValue(propId, out val) == 0 ? (val as string ?? "") : "";
        }

        public static int GetCachedInt(IUIAutomationElement el, int propId)
        {
            if (el == null) return 0;
            object val;
            return el.GetCachedPropertyValue(propId, out val) == 0 && val is int ? (int)val : 0;
        }

        public static bool GetCachedBool(IUIAutomationElement el, int propId)
        {
            if (el == null) return false;
            object val;
            return el.GetCachedPropertyValue(propId, out val) == 0 && val is bool && (bool)val;
        }

        public static void ReleaseCom(object obj)
        {
            if (obj != null && Marshal.IsComObject(obj))
            {
                try { Marshal.ReleaseComObject(obj); } catch { }
            }
        }
    }

    public static class NativeMethods
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int WM_DPICHANGED = 0x02E0;
        public const int MA_NOACTIVATE = 3;
        public const int ULW_ALPHA = 0x00000002;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_SHOWWINDOW = 0x0040;

        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;

        public const ushort VK_LSHIFT = 0xA0;
        public const ushort VK_LCONTROL = 0xA2;
        public const ushort VK_3 = 0x33;
        public const ushort VK_4 = 0x34;
        public const ushort VK_5 = 0x35;

        public const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        public const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        public const uint SPI_GETTHREADLOCALINPUTSETTINGS = 0x104E;
        public const uint IMAGE_ICON = 1;
        public const uint LR_DEFAULTCOLOR = 0x0000;
        public static readonly IntPtr IDI_APPLICATION = new IntPtr(32512);

        public delegate void WinEventDelegate(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern IntPtr LoadImage(IntPtr hInst, IntPtr lpszName, uint uType, int cxDesired, int cyDesired, uint fuLoad);

        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr hmodWinEventProc,
            WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UnhookWinEvent(IntPtr hWinEventHook);

        public const uint TF_PROFILETYPE_INPUTPROCESSOR = 1;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int cx;
            public int cy;
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct GUITHREADINFO
        {
            public int cbSize;
            public uint flags;
            public IntPtr hwndActive;
            public IntPtr hwndFocus;
            public IntPtr hwndCapture;
            public IntPtr hwndMenuOwner;
            public IntPtr hwndMoveSize;
            public IntPtr hwndCaret;
            public RECT rcCaret;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct LASTINPUTINFO
        {
            public uint cbSize;
            public uint dwTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TF_INPUTPROCESSORPROFILE
        {
            public uint dwProfileType;
            public ushort langid;
            public Guid clsid;
            public Guid guidProfile;
            public Guid catid;
            public IntPtr hklSubstitute;
            public uint dwCaps;
            public IntPtr hkl;
            public uint dwFlags;
        }

        [ComImport]
        [Guid("71C6E74C-0F28-11D8-A82A-00065B84435C")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface ITfInputProcessorProfileMgr
        {
            [PreserveSig] int ActivateProfile(uint dwProfileType, ushort langid, ref Guid clsid, ref Guid guidProfile, IntPtr hkl, uint dwFlags);
            [PreserveSig] int DeactivateProfile(uint dwProfileType, ushort langid, ref Guid clsid, ref Guid guidProfile, IntPtr hkl, uint dwFlags);
            [PreserveSig] int GetProfile(uint dwProfileType, ushort langid, ref Guid clsid, ref Guid guidProfile, IntPtr hkl, out TF_INPUTPROCESSORPROFILE pProfile);
            [PreserveSig] int EnumProfiles(ushort langid, out IntPtr ppEnum);
            [PreserveSig] int ReleaseInputProcessor(ref Guid rclsid, uint dwFlags);
            [PreserveSig] int RegisterProfile(ref Guid rclsid, ushort langid, ref Guid guidProfile, [MarshalAs(UnmanagedType.LPWStr)] string pchDesc, uint cchDesc, [MarshalAs(UnmanagedType.LPWStr)] string pchIconFile, uint cchFile, uint uIconIndex, IntPtr hklsubstitute, uint dwPreferredLayout, bool bEnabledByDefault, uint dwFlags);
            [PreserveSig] int UnregisterProfile(ref Guid rclsid, ushort langid, ref Guid guidProfile, uint dwFlags);
            [PreserveSig] int GetActiveProfile(ref Guid catid, out TF_INPUTPROCESSORPROFILE pProfile);
        }

        [DllImport("msctf.dll")]
        public static extern int TF_CreateInputProcessorProfiles([MarshalAs(UnmanagedType.IUnknown)] out object ppip);

        [DllImport("user32.dll")]
        public static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll")]
        public static extern int SetWindowLong(IntPtr hwnd, int index, int newStyle);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetLastInputInfo(ref LASTINPUTINFO plii);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode, uint uMapType);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);

        [DllImport("user32.dll")]
        public static extern IntPtr GetKeyboardLayout(uint idThread);

        [DllImport("kernel32.dll")]
        public static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SetProcessWorkingSetSize(IntPtr hProcess, IntPtr dwMinimumWorkingSetSize, IntPtr dwMaximumWorkingSetSize);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize,
            IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll", ExactSpelling = true)]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll", ExactSpelling = true)]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool SystemParametersInfo(uint uiAction, uint uiParam, out bool pvParam, uint fWinIni);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        public static uint TryGetWindowDpi(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return 0;
            try { return GetDpiForWindow(hwnd); }
            catch { return 0; }
        }

        private static INPUT MakeKeyInput(ushort vk, bool keyUp)
        {
            INPUT input = new INPUT();
            input.type = INPUT_KEYBOARD;
            input.U.ki.wVk = vk;
            input.U.ki.wScan = (ushort)MapVirtualKey(vk, 0);
            input.U.ki.dwFlags = keyUp ? KEYEVENTF_KEYUP : 0;
            return input;
        }

        // Release Shift before Ctrl so Rime's ascii_composer never mistakes it for a standalone Shift tap.
        public static bool SendCtrlShiftKey(ushort vkKey)
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(VK_LCONTROL, false),
                MakeKeyInput(VK_LSHIFT, false),
                MakeKeyInput(vkKey, false),
                MakeKeyInput(vkKey, true),
                MakeKeyInput(VK_LSHIFT, true),
                MakeKeyInput(VK_LCONTROL, true)
            };
            uint sent = SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
            return sent == (uint)inputs.Length;
        }

        public static void EnsureTopmostNoActivate(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
            }
        }

        public static void ReassertTopmostNoActivate(IntPtr hwnd)
        {
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            }
        }

        public static void MoveWindowPixelPos(IntPtr hwnd, int pxX, int pxY)
        {
            if (hwnd != IntPtr.Zero)
            {
                SetWindowPos(hwnd, IntPtr.Zero, pxX, pxY, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
        }

        public static void TrimProcessMemory()
        {
            try
            {
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized);
                GC.WaitForPendingFinalizers();
                SetProcessWorkingSetSize(GetCurrentProcess(), new IntPtr(-1), new IntPtr(-1));
            }
            catch { }
        }
    }

    public enum ImeCheckState
    {
        Weasel,
        NotWeasel,
        Unknown
    }

    public static class ImeWatcher
    {
        public static readonly Guid WeaselClsid = new Guid("A3F4CDED-B1E9-41EE-9CA6-7B4D0DE6CB0A");
        private static readonly Guid TipKeyboardCat = new Guid("34745C63-B2F0-4784-8B67-5E12C8701A31");
        private static readonly uint CurrentPid = (uint)Process.GetCurrentProcess().Id;
        private static readonly Regex WeaselNameRegex = new Regex(@"(?i)小狼毫|weasel|\brime\b", RegexOptions.Compiled);
        private static readonly HashSet<string> ShellWindowClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "TopLevelWindowForOverflowXamlIsland",
            "Progman",
            "WorkerW",
            "#32768"
        };

        private static readonly object _uiaSync = new object();
        private static NativeUia.IUIAutomationCacheRequest _trayButtonCache;
        private static NativeUia.IUIAutomationCondition _buttonCondition;
        private static object _cachedObj;
        private static NativeMethods.ITfInputProcessorProfileMgr _cachedMgr;
        private static bool _tsfInitFailed;
        private static NativeUia.IUIAutomationElement _cachedTrayIndicator;
        private static NativeUia.IUIAutomationElement _cachedModeButton;
        private static IntPtr _cachedModeHwnd = IntPtr.Zero;
        private static bool _cachedIndicatorIsWin10;
        private static DateTime _lastFailedTraySearchUtc = DateTime.MinValue;
        private static int _failedTraySearchCount;

        public static bool IsPerWindowImeEnabled()
        {
            try
            {
                bool threadLocal;
                if (NativeMethods.SystemParametersInfo(NativeMethods.SPI_GETTHREADLOCALINPUTSETTINGS, 0, out threadLocal, 0))
                {
                    return threadLocal;
                }
            }
            catch { }
            return false;
        }

        private static bool EnsureTrayUiaHelpers(NativeUia.IUIAutomation uia)
        {
            if (uia == null) return false;
            if (_trayButtonCache == null)
            {
                NativeUia.IUIAutomationCacheRequest req;
                if (uia.CreateCacheRequest(out req) != 0 || req == null) return false;
                req.put_TreeScope(NativeUia.TreeScope_Element);
                req.AddProperty(NativeUia.UIA_NamePropertyId);
                req.AddProperty(NativeUia.UIA_ClassNamePropertyId);
                _trayButtonCache = req;
            }
            if (_buttonCondition == null)
            {
                NativeUia.IUIAutomationCondition cond;
                if (uia.CreatePropertyCondition(NativeUia.UIA_ControlTypePropertyId, NativeUia.UIA_ButtonControlTypeId, out cond) != 0 || cond == null)
                    return false;
                _buttonCondition = cond;
            }
            return true;
        }

        public static void ResetTraySearchBackoff()
        {
            lock (_uiaSync)
            {
                _failedTraySearchCount = 0;
                _lastFailedTraySearchUtc = DateTime.MinValue;
            }
        }

        private static bool IsChineseLangId(ushort langId)
        {
            return langId == 0x0804 || langId == 0x0404 || langId == 0x0C04 || langId == 0x1004 || langId == 0x1404;
        }

        public static uint GetIdleMilliseconds()
        {
            try
            {
                NativeMethods.LASTINPUTINFO info = new NativeMethods.LASTINPUTINFO();
                info.cbSize = (uint)Marshal.SizeOf(typeof(NativeMethods.LASTINPUTINFO));
                if (NativeMethods.GetLastInputInfo(ref info))
                {
                    return unchecked((uint)Environment.TickCount - info.dwTime);
                }
            }
            catch { }
            return 0;
        }

        public static bool IsForegroundOwnedByCurrentProcess()
        {
            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                uint pid;
                NativeMethods.GetWindowThreadProcessId(fg, out pid);
                return pid == CurrentPid;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsShellOrOwnWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return true;
            try
            {
                uint pid;
                NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
                if (pid == CurrentPid) return true;

                StringBuilder sb = new StringBuilder(64);
                int len = NativeMethods.GetClassName(hwnd, sb, sb.Capacity);
                if (len > 0 && ShellWindowClasses.Contains(sb.ToString()))
                {
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static uint GetFocusedThreadId(IntPtr fg)
        {
            uint pid;
            uint fgTid = NativeMethods.GetWindowThreadProcessId(fg, out pid);
            if (fgTid == 0) return 0;

            NativeMethods.GUITHREADINFO info = new NativeMethods.GUITHREADINFO();
            info.cbSize = Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO));
            if (NativeMethods.GetGUIThreadInfo(fgTid, ref info) && info.hwndFocus != IntPtr.Zero)
            {
                uint focusPid;
                uint focusTid = NativeMethods.GetWindowThreadProcessId(info.hwndFocus, out focusPid);
                if (focusTid != 0) return focusTid;
            }
            return fgTid;
        }

        private static NativeMethods.ITfInputProcessorProfileMgr EnsureProfileMgr()
        {
            if (_cachedMgr != null) return _cachedMgr;
            if (_tsfInitFailed) return null;

            try
            {
                object obj;
                int hr = NativeMethods.TF_CreateInputProcessorProfiles(out obj);
                if (hr == 0 && obj != null)
                {
                    NativeMethods.ITfInputProcessorProfileMgr mgr = obj as NativeMethods.ITfInputProcessorProfileMgr;
                    if (mgr != null)
                    {
                        _cachedObj = obj;
                        _cachedMgr = mgr;
                        return _cachedMgr;
                    }
                    if (Marshal.IsComObject(obj))
                    {
                        try { Marshal.ReleaseComObject(obj); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("ImeWatcher.EnsureProfileMgr", ex);
            }
            _tsfInitFailed = true;
            return null;
        }

        private static void ClearCachedTrayElements()
        {
            NativeUia.IUIAutomationElement ind = _cachedTrayIndicator;
            NativeUia.IUIAutomationElement mode = _cachedModeButton;
            _cachedTrayIndicator = null;
            _cachedModeButton = null;
            _cachedModeHwnd = IntPtr.Zero;
            _cachedIndicatorIsWin10 = false;
            NativeUia.ReleaseCom(ind);
            if (!ReferenceEquals(mode, ind)) NativeUia.ReleaseCom(mode);
        }

        public static void Dispose()
        {
            // UI Automation can block inside Explorer. Never stall the UI on shutdown.
            if (System.Threading.Monitor.TryEnter(_uiaSync))
            {
                try
                {
                    ClearCachedTrayElements();
                }
                finally { System.Threading.Monitor.Exit(_uiaSync); }
            }
            _cachedMgr = null;
            if (_cachedObj != null && Marshal.IsComObject(_cachedObj))
            {
                try { Marshal.ReleaseComObject(_cachedObj); } catch { }
            }
            _cachedObj = null;
        }

        private static bool IsModeButtonName(string name)
        {
            return name.IndexOf("左键切换模式", StringComparison.Ordinal) >= 0
                || name.IndexOf("click to switch", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("ime mode", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsImeLanguageIndicatorName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || IsModeButtonName(name)) return false;
            if (name.IndexOf("小狼毫状态栏", StringComparison.Ordinal) >= 0
                || name.IndexOf("Wolfff", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            // Require official taskbar input-indicator wording so we never match Wolfff's or Weasel's own tray icons.
            return name.IndexOf("任务栏输入指示", StringComparison.Ordinal) >= 0
                || name.IndexOf("tray input indicator", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("input indicator", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("windows 键 + 空格", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("windows key + space", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("若要切换输入法", StringComparison.Ordinal) >= 0
                || name.IndexOf("to switch input methods", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsWin10InputIndicatorButton(string cls, string name)
        {
            return cls.Equals("InputIndicatorButton", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(name)
                && !IsModeButtonName(name)
                && name.IndexOf("小狼毫状态栏", StringComparison.Ordinal) < 0
                && name.IndexOf("Wolfff", StringComparison.OrdinalIgnoreCase) < 0;
        }

        private static bool IsWeaselModeButtonName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return name.IndexOf("左键切换模式", StringComparison.Ordinal) >= 0
                || name.IndexOf("左鍵切換模式", StringComparison.Ordinal) >= 0
                || name.IndexOf("left-click to switch modes", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool IsKnownNonWeaselModeButtonName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return name.IndexOf("中文模式", StringComparison.Ordinal) >= 0
                || name.IndexOf("英语模式", StringComparison.Ordinal) >= 0
                || name.IndexOf("英文模式", StringComparison.Ordinal) >= 0
                || name.IndexOf("单击右键以查看更多选项", StringComparison.Ordinal) >= 0
                || name.IndexOf("chinese mode", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("english mode", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("right-click to see more options", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("click right mouse button", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static NativeUia.IUIAutomationElement SearchScopeForImeIndicator(NativeUia.IUIAutomation uia,
            NativeUia.IUIAutomationElement scope, out bool isWin10Button, out NativeUia.IUIAutomationElement modeButton)
        {
            isWin10Button = false;
            modeButton = null;
            if (scope == null || !EnsureTrayUiaHelpers(uia)) return null;

            NativeUia.IUIAutomationElementArray buttons;
            if (scope.FindAllBuildCache(NativeUia.TreeScope_Descendants, _buttonCondition, _trayButtonCache, out buttons) != 0 || buttons == null)
                return null;
            NativeUia.IUIAutomationElement fallbackWin10 = null;
            try
            {
                int count;
                if (buttons.get_Length(out count) != 0 || count <= 0) return null;

                for (int i = 0; i < count; i++)
                {
                    NativeUia.IUIAutomationElement btn;
                    if (buttons.GetElement(i, out btn) != 0 || btn == null) continue;
                    bool keep = false;
                    try
                    {
                        string name = NativeUia.GetCachedString(btn, NativeUia.UIA_NamePropertyId);
                        string cls = NativeUia.GetCachedString(btn, NativeUia.UIA_ClassNamePropertyId);

                        // Classify Win10's classic InputIndicatorButton before the wording check,
                        // because its Name ("任务栏输入指示 - 中文(简体，中国)") never contains the IME name.
                        if (cls.Equals("InputIndicatorButton", StringComparison.OrdinalIgnoreCase))
                        {
                            if (fallbackWin10 == null && IsWin10InputIndicatorButton(cls, name))
                            {
                                fallbackWin10 = btn;
                                keep = true;
                            }
                            continue;
                        }

                        if (cls.Equals("IMEModeButton", StringComparison.OrdinalIgnoreCase))
                        {
                            if (modeButton == null)
                            {
                                modeButton = btn;
                                keep = true;
                            }
                            continue;
                        }

                        if (IsImeLanguageIndicatorName(name))
                        {
                            keep = true;
                            NativeUia.ReleaseCom(fallbackWin10);
                            fallbackWin10 = null;
                            NativeUia.ReleaseCom(modeButton);
                            modeButton = null;
                            return btn;
                        }
                    }
                    catch { }
                    finally
                    {
                        if (!keep) NativeUia.ReleaseCom(btn);
                    }
                }
                if (fallbackWin10 != null)
                {
                    isWin10Button = true;
                    return fallbackWin10;
                }
                NativeUia.ReleaseCom(modeButton);
                modeButton = null;
                return null;
            }
            finally
            {
                NativeUia.ReleaseCom(buttons);
            }
        }

        private static NativeUia.IUIAutomationElement FindTaskbarImeIndicator(IntPtr hTray, IntPtr hNotify,
            out bool isWin10Button, out NativeUia.IUIAutomationElement modeButton)
        {
            isWin10Button = false;
            modeButton = null;
            // Exponential backoff (3s -> 6s -> 12s -> 30s) when the taskbar indicator is absent.
            if (_failedTraySearchCount > 0)
            {
                double waitSec = Math.Min(30.0, 3.0 * (1 << Math.Min(3, _failedTraySearchCount - 1)));
                if ((DateTime.UtcNow - _lastFailedTraySearchUtc).TotalSeconds < waitSec) return null;
            }

            try
            {
                NativeUia.IUIAutomation uia = NativeUia.Get();
                if (uia == null) return null;
                NativeUia.IUIAutomationElement found = null;
                if (hNotify != IntPtr.Zero)
                {
                    NativeUia.IUIAutomationElement notifyEl;
                    if (uia.ElementFromHandle(hNotify, out notifyEl) == 0 && notifyEl != null)
                    {
                        try { found = SearchScopeForImeIndicator(uia, notifyEl, out isWin10Button, out modeButton); }
                        finally { NativeUia.ReleaseCom(notifyEl); }
                    }
                }
                if (found == null)
                {
                    NativeUia.IUIAutomationElement trayEl = null;
                    try
                    {
                        if (hTray != IntPtr.Zero)
                        {
                            uia.ElementFromHandle(hTray, out trayEl);
                        }
                        else
                        {
                            NativeUia.IUIAutomationElement root = null;
                            NativeUia.IUIAutomationCondition cond = null;
                            try
                            {
                                if (uia.GetRootElement(out root) == 0 && root != null
                                    && uia.CreatePropertyCondition(NativeUia.UIA_ClassNamePropertyId, "Shell_TrayWnd", out cond) == 0 && cond != null)
                                {
                                    root.FindFirst(NativeUia.TreeScope_Children, cond, out trayEl);
                                }
                            }
                            finally
                            {
                                NativeUia.ReleaseCom(cond);
                                NativeUia.ReleaseCom(root);
                            }
                        }
                        if (trayEl != null)
                            found = SearchScopeForImeIndicator(uia, trayEl, out isWin10Button, out modeButton);
                    }
                    finally
                    {
                        NativeUia.ReleaseCom(trayEl);
                    }
                }
                if (found != null)
                {
                    _failedTraySearchCount = 0;
                    _lastFailedTraySearchUtc = DateTime.MinValue;
                    return found;
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("ImeWatcher.FindTaskbarImeIndicator", ex);
            }

            _failedTraySearchCount = Math.Min(4, _failedTraySearchCount + 1);
            _lastFailedTraySearchUtc = DateTime.UtcNow;
            return null;
        }

        private static bool IsAcceptedIndicator(NativeUia.IUIAutomationElement btn, bool knownWin10, out string name)
        {
            name = NativeUia.GetCurrentString(btn, NativeUia.UIA_NamePropertyId);
            if (knownWin10)
            {
                return !string.IsNullOrWhiteSpace(name)
                    && !IsModeButtonName(name)
                    && name.IndexOf("小狼毫状态栏", StringComparison.Ordinal) < 0
                    && name.IndexOf("Wolfff", StringComparison.OrdinalIgnoreCase) < 0;
            }
            return IsImeLanguageIndicatorName(name);
        }

        private static bool IsImeDisabledModeButtonName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            return name.IndexOf("已禁用输入法", StringComparison.Ordinal) >= 0
                || name.IndexOf("已停用輸入法", StringComparison.Ordinal) >= 0
                || name.IndexOf("输入法已禁用", StringComparison.Ordinal) >= 0
                || name.IndexOf("輸入法已停用", StringComparison.Ordinal) >= 0
                || name.IndexOf("ime is disabled", StringComparison.OrdinalIgnoreCase) >= 0
                || name.IndexOf("ime disabled", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static bool HasWin10ModeDetail(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            string trimmed = name.Trim();
            if (trimmed.Equals("输入法模式图标", StringComparison.Ordinal)
                || trimmed.Equals("输入法模式指示器", StringComparison.Ordinal)
                || trimmed.Equals("輸入法模式圖示", StringComparison.Ordinal)
                || trimmed.Equals("ime mode icon", StringComparison.OrdinalIgnoreCase)
                || trimmed.Equals("ime mode indicator", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            return trimmed.IndexOf(" - ", StringComparison.Ordinal) >= 0
                || trimmed.IndexOf('\n') >= 0
                || IsKnownNonWeaselModeButtonName(trimmed);
        }

        private static ImeCheckState TryCheckWin10ModeButton(IntPtr hMode, out bool imeDisabled)
        {
            imeDisabled = false;
            try
            {
                if (hMode != IntPtr.Zero && (_cachedModeButton == null || _cachedModeHwnd != hMode))
                {
                    NativeUia.IUIAutomation uia = NativeUia.Get();
                    NativeUia.IUIAutomationElement modeEl = null;
                    if (uia != null && uia.ElementFromHandle(hMode, out modeEl) == 0)
                    {
                        NativeUia.IUIAutomationElement old = _cachedModeButton;
                        _cachedModeButton = modeEl;
                        _cachedModeHwnd = hMode;
                        if (!ReferenceEquals(old, modeEl)) NativeUia.ReleaseCom(old);
                    }
                }
                if (_cachedModeButton == null) return ImeCheckState.Unknown;
                if (NativeUia.GetCurrentBool(_cachedModeButton, NativeUia.UIA_IsOffscreenPropertyId)) return ImeCheckState.Unknown;
                string modeName = NativeUia.GetCurrentString(_cachedModeButton, NativeUia.UIA_NamePropertyId);
                if (IsWeaselModeButtonName(modeName) || WeaselNameRegex.IsMatch(modeName))
                {
                    return ImeCheckState.Weasel;
                }
                if (IsImeDisabledModeButtonName(modeName))
                {
                    imeDisabled = true;
                    return ImeCheckState.Unknown;
                }
                if (HasWin10ModeDetail(modeName))
                {
                    return ImeCheckState.NotWeasel;
                }
            }
            catch
            {
                ClearCachedTrayElements();
            }
            return ImeCheckState.Unknown;
        }

        private static ImeCheckState EvaluateTaskbarIndicator(string name, bool isWin10Button, out bool imeDisabled)
        {
            imeDisabled = false;
            if (WeaselNameRegex.IsMatch(name))
            {
                return ImeCheckState.Weasel;
            }
            if (!isWin10Button)
            {
                return ImeCheckState.NotWeasel;
            }
            // Win10's InputIndicatorButton only exposes language name, never IME name;
            // inspect IMEModeButton which always tracks the live foreground window.
            return TryCheckWin10ModeButton(IntPtr.Zero, out imeDisabled);
        }

        // Reads the live Windows taskbar input indicator via UI Automation (called from an MTA background thread).
        private static ImeCheckState TryCheckTaskbarIndicator(out bool imeDisabled)
        {
            imeDisabled = false;
            lock (_uiaSync)
            {
                // Fast Win32 path for Windows 10's classic taskbar: avoids expensive Shell_TrayWnd UIA walks
                // and reads IMEModeButton directly (tracks live foreground IME even for thread-local Ctrl+Shift switches).
                IntPtr hTray = NativeMethods.FindWindow("Shell_TrayWnd", null);
                IntPtr hNotify = hTray != IntPtr.Zero
                    ? NativeMethods.FindWindowEx(hTray, IntPtr.Zero, "TrayNotifyWnd", null)
                    : IntPtr.Zero;
                IntPtr hInd = hNotify != IntPtr.Zero
                    ? NativeMethods.FindWindowEx(hNotify, IntPtr.Zero, "TrayInputIndicatorWClass", null)
                    : IntPtr.Zero;
                IntPtr hBtn = hInd != IntPtr.Zero
                    ? NativeMethods.FindWindowEx(hInd, IntPtr.Zero, "InputIndicatorButton", null)
                    : IntPtr.Zero;
                if (hInd != IntPtr.Zero && hBtn != IntPtr.Zero)
                {
                    if (_cachedTrayIndicator != null)
                    {
                        NativeUia.ReleaseCom(_cachedTrayIndicator);
                        _cachedTrayIndicator = null;
                    }
                    _cachedIndicatorIsWin10 = true;

                    IntPtr hMode = NativeMethods.FindWindowEx(hInd, IntPtr.Zero, "IMEModeButton", null);
                    if (hMode != IntPtr.Zero && NativeMethods.IsWindowVisible(hMode))
                    {
                        ImeCheckState modeState = TryCheckWin10ModeButton(hMode, out imeDisabled);
                        if (modeState != ImeCheckState.Unknown)
                        {
                            return modeState;
                        }
                    }
                    else if (NativeMethods.IsWindowVisible(hInd) && NativeMethods.IsWindowVisible(hBtn))
                    {
                        // Language indicator is visible, but IMEModeButton is hidden -> non-IME keyboard layout (e.g. English).
                        return ImeCheckState.NotWeasel;
                    }
                    return ImeCheckState.Unknown;
                }

                try
                {
                    if (_cachedTrayIndicator != null)
                    {
                        string cachedName;
                        if (IsAcceptedIndicator(_cachedTrayIndicator, _cachedIndicatorIsWin10, out cachedName))
                        {
                            return EvaluateTaskbarIndicator(cachedName, _cachedIndicatorIsWin10, out imeDisabled);
                        }
                        ClearCachedTrayElements();
                    }
                }
                catch
                {
                    ClearCachedTrayElements();
                }

                bool isWin10;
                NativeUia.IUIAutomationElement modeBtn;
                NativeUia.IUIAutomationElement found = FindTaskbarImeIndicator(hTray, hNotify, out isWin10, out modeBtn);
                if (found != null)
                {
                    bool cached = false;
                    try
                    {
                        string name;
                        if (IsAcceptedIndicator(found, isWin10, out name))
                        {
                            ClearCachedTrayElements();
                            _cachedTrayIndicator = found;
                            _cachedModeButton = isWin10 ? modeBtn : null;
                            if (!isWin10) NativeUia.ReleaseCom(modeBtn);
                            _cachedModeHwnd = IntPtr.Zero;
                            _cachedIndicatorIsWin10 = isWin10;
                            cached = true;
                            return EvaluateTaskbarIndicator(name, isWin10, out imeDisabled);
                        }
                    }
                    catch
                    {
                        ClearCachedTrayElements();
                    }
                    finally
                    {
                        if (!cached)
                        {
                            NativeUia.ReleaseCom(found);
                            if (!ReferenceEquals(modeBtn, found)) NativeUia.ReleaseCom(modeBtn);
                        }
                    }
                }
                return ImeCheckState.Unknown;
            }
        }

        // Background-thread-safe check:
        // 1) Taskbar UIA indicator first (Win11 full tooltip; Win10 IMEModeButton tracking live foreground IME).
        // 2) Fallback to GetGUIThreadInfo + GetKeyboardLayout when taskbar UIA is unavailable or IME-disabled.
        public static ImeCheckState CheckWeaselBackground(out bool imeDisabled)
        {
            ImeCheckState uiaState = TryCheckTaskbarIndicator(out imeDisabled);
            if (uiaState != ImeCheckState.Unknown)
            {
                return uiaState;
            }

            try
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg != IntPtr.Zero && !IsShellOrOwnWindow(fg))
                {
                    uint tid = GetFocusedThreadId(fg);
                    if (tid != 0)
                    {
                        IntPtr hkl = NativeMethods.GetKeyboardLayout(tid);
                        if (hkl != IntPtr.Zero)
                        {
                            ushort langId = (ushort)(hkl.ToInt64() & 0xFFFF);
                            if (langId != 0 && !IsChineseLangId(langId))
                            {
                                imeDisabled = false;
                                return ImeCheckState.NotWeasel;
                            }
                        }
                    }
                }
            }
            catch { }

            return ImeCheckState.Unknown;
        }

        // STA UI-thread fallback only when taskbar UIA and keyboard layout are both inconclusive.
        public static ImeCheckState CheckWeaselTsfFallback()
        {
            // In per-window IME mode, GetActiveProfile only reflects RimeBar's own thread, not the foreground window.
            if (IsPerWindowImeEnabled())
            {
                return ImeCheckState.Unknown;
            }
            try
            {
                NativeMethods.ITfInputProcessorProfileMgr mgr = EnsureProfileMgr();
                if (mgr != null)
                {
                    Guid catid = TipKeyboardCat;
                    NativeMethods.TF_INPUTPROCESSORPROFILE prof;
                    int activeHr = mgr.GetActiveProfile(ref catid, out prof);
                    if (activeHr == 0)
                    {
                        return (prof.dwProfileType == NativeMethods.TF_PROFILETYPE_INPUTPROCESSOR
                            && prof.clsid == WeaselClsid)
                            ? ImeCheckState.Weasel
                            : ImeCheckState.NotWeasel;
                    }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("ImeWatcher.CheckWeaselTsfFallback", ex);
                Dispose();
            }

            return ImeCheckState.Unknown;
        }
    }
}

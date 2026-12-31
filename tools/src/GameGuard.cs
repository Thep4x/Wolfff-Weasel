using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace RimeBar
{
    // Runs on the existing IME worker. No global keyboard hooks or injected input.
    internal sealed class GameGuard
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct CursorInfo
        {
            public int size, flags;
            public IntPtr cursor;
            public NativeMethods.POINT point;
        }
        [DllImport("user32.dll")] private static extern bool GetCursorInfo(ref CursorInfo info);
        [DllImport("user32.dll")] private static extern bool GetClipCursor(out NativeMethods.RECT rect);
        [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);

        private static NativeUia.IUIAutomationCacheRequest _focusCache;
        private static NativeUia.IUIAutomationCacheRequest EnsureFocusCache(NativeUia.IUIAutomation uia)
        {
            if (_focusCache == null && uia != null)
            {
                NativeUia.IUIAutomationCacheRequest req;
                if (uia.CreateCacheRequest(out req) == 0 && req != null)
                {
                    req.put_TreeScope(NativeUia.TreeScope_Element);
                    req.AddProperty(NativeUia.UIA_ProcessIdPropertyId);
                    req.AddProperty(NativeUia.UIA_ControlTypePropertyId);
                    req.AddProperty(NativeUia.UIA_IsTextPatternAvailablePropertyId);
                    req.AddProperty(NativeUia.UIA_IsValuePatternAvailablePropertyId);
                    _focusCache = req;
                }
            }
            return _focusCache;
        }

        private readonly string path = Path.Combine(Path.GetTempPath(), "wolfff-game-guard.txt");
        private IntPtr window;
        private uint process;
        private string processApp;
        private long written;
        private int lastFocusCheck;
        private bool textFocus;
        internal volatile bool Enabled = LocalPrefs.GetFlag("game_guard", true);

        private static bool IsGameSurface(IntPtr fg, out uint pid)
        {
            pid = 0;
            CursorInfo c = new CursorInfo { size = Marshal.SizeOf(typeof(CursorInfo)) };
            if (!GetCursorInfo(ref c) || c.flags != 0) return false;
            uint thread = NativeMethods.GetWindowThreadProcessId(fg, out pid);
            var info = new NativeMethods.GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(NativeMethods.GUITHREADINFO)) };
            if (thread == 0 || !NativeMethods.GetGUIThreadInfo(thread, ref info) || info.flags != 0 ||
                info.hwndFocus != fg || info.hwndCaret != IntPtr.Zero || info.hwndActive != fg) return false;
            NativeMethods.RECT rect, clip;
            if (!NativeMethods.GetWindowRect(fg, out rect) || !GetClipCursor(out clip)) return false;
            var screen = Screen.FromHandle(fg).Bounds;
            if (rect.Left > screen.Left || rect.Top > screen.Top || rect.Right < screen.Right || rect.Bottom < screen.Bottom)
                return false;
            var desktop = SystemInformation.VirtualScreen;
            bool confined = clip.Left >= screen.Left && clip.Top >= screen.Top &&
                clip.Right <= screen.Right && clip.Bottom <= screen.Bottom &&
                (clip.Right - clip.Left < desktop.Width || clip.Bottom - clip.Top < desktop.Height);
            int state;
            bool exclusive = SHQueryUserNotificationState(out state) == 0 && state == 3; // QUNS_RUNNING_D3D_FULL_SCREEN
            if (!confined && !exclusive)
            {
                // On one monitor a game may clip to exactly the desktop rectangle.
                var name = new StringBuilder(80);
                NativeMethods.GetClassName(fg, name, name.Capacity);
                string cls = name.ToString();
                if (cls != "UnityWndClass" && cls != "UnrealWindow" && cls != "SDL_app" && cls != "GLFW30") return false;
            }
            return NativeMethods.GetForegroundWindow() == fg;
        }

        // Some chat overlays use an accessibility edit control instead of a Win32 caret.
        // Read control metadata only, never the text or the window title.
        private static bool HasTextFocus(uint pid)
        {
            NativeUia.IUIAutomation uia = NativeUia.Get();
            NativeUia.IUIAutomationCacheRequest req = EnsureFocusCache(uia);
            if (uia == null || req == null) return true;
            NativeUia.IUIAutomationElement focused;
            if (uia.GetFocusedElementBuildCache(req, out focused) != 0 || focused == null) return true;
            try
            {
                if (NativeUia.GetCachedInt(focused, NativeUia.UIA_ProcessIdPropertyId) != (int)pid) return true;
                int type = NativeUia.GetCachedInt(focused, NativeUia.UIA_ControlTypePropertyId);
                return type == NativeUia.UIA_EditControlTypeId || type == NativeUia.UIA_DocumentControlTypeId
                    || NativeUia.GetCachedBool(focused, NativeUia.UIA_IsTextPatternAvailablePropertyId)
                    || NativeUia.GetCachedBool(focused, NativeUia.UIA_IsValuePatternAvailablePropertyId);
            }
            finally
            {
                NativeUia.ReleaseCom(focused);
            }
        }

        public void Clear()
        {
            if (window == IntPtr.Zero) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException) { if (File.Exists(path)) return; }
            catch (UnauthorizedAccessException) { }
            window = IntPtr.Zero;
            process = 0;
            processApp = null;
        }

        public bool Update(IntPtr fg, bool external)
        {
            try
            {
                uint pid;
                if (Enabled && external && IsGameSurface(fg, out pid))
                {
                    int tick = Environment.TickCount;
                    if (fg != window || process != pid || unchecked((uint)(tick - lastFocusCheck)) >= 400)
                    {
                        textFocus = HasTextFocus(pid);
                        lastFocusCheck = tick;
                    }
                    if (textFocus || !Enabled || NativeMethods.GetForegroundWindow() != fg)
                    {
                        Clear();
                        return false;
                    }
                    long now = (DateTime.UtcNow.Ticks - 621355968000000000L) / TimeSpan.TicksPerSecond;
                    if (window == fg && pid == process && now >= written && now - written < 2) return true;
                    string app = (pid == process && processApp != null) ? processApp : null;
                    if (app == null)
                    {
                        using (var p = Process.GetProcessById((int)pid)) app = p.ProcessName.ToLowerInvariant() + ".exe";
                    }
                    // Short lease: atomic replace avoids empty reads in Lua, without forcing disk fsync.
                    AtomicFile.WriteUtf8NoBom(path, now + "\n" + app, null, false);
                    process = pid;
                    processApp = app;
                    window = fg;
                    written = now;
                    return true;
                }
            }
            catch (Exception) { /* Inaccessible or retired foreground window: leave Shift alone. */ }
            Clear();
            return false;
        }
    }
}

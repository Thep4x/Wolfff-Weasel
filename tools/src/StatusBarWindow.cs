using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace RimeBar
{
    // Pure GDI+ palette & tray icon helper so the resident status-bar daemon never loads WPF.
    internal static class BarAppearance
    {
        public static Color BarMain = FromHex("#F3F5FA");
        public static Color BarPaper = Color.White;
        public static Color BarBorder = FromHex("#D3D8E6");
        public static Color BarDivider = FromHex("#DCE0EC");
        public static Color BarText = FromHex("#4C4F69");
        public static Color BarAccent = FromHex("#5868D6");
        public static Color BarHover = FromHex("#E2E6F8");
        public static Color BarActive = FromHex("#B4BEFE");
        public static Color BarGrip = FromHex("#B5BACB");
        public static Color ShadowColor = FromHex("#4C4F69");

        private static readonly Color DefaultAccent = FromHex("#5868D6");

        private static Color FromHex(string hex)
        {
            string s = (hex ?? "").Trim().TrimStart('#');
            if (s.Length == 6)
            {
                int r = int.Parse(s.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int g = int.Parse(s.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                int b = int.Parse(s.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                return Color.FromArgb(255, r, g, b);
            }
            return Color.White;
        }

        private static Color Mix(Color a, Color b, double ratio)
        {
            return Color.FromArgb(255,
                (int)Math.Round(a.R + (b.R - a.R) * ratio),
                (int)Math.Round(a.G + (b.G - a.G) * ratio),
                (int)Math.Round(a.B + (b.B - a.B) * ratio));
        }

        private static double Channel(byte value)
        {
            double c = value / 255.0;
            return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        private static double Light(Color c)
        {
            return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B);
        }

        private static Color Ink(Color bg) { return Light(bg) > 0.179 ? Color.Black : Color.White; }

        private static Color Readable(Color fg, Color bg)
        {
            double a = Light(bg) + 0.05;
            for (int n = 0; n < 24; n++)
            {
                double b = Light(fg) + 0.05;
                if (Math.Max(a, b) >= 4.5 * Math.Min(a, b)) return fg;
                fg = Mix(fg, Ink(bg), 0.15);
            }
            return Ink(bg);
        }

        private static Color Opaque(Color c) { return Color.FromArgb(255, c.R, c.G, c.B); }

        internal static bool TryParseWeaselColor(string raw, string colorFormat, out Color color)
        {
            color = Color.Empty;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            string s = raw.Trim();
            bool isCssHash = s.StartsWith("#", StringComparison.Ordinal);
            if (isCssHash) s = s.Substring(1);
            else if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            else return false;

            if (s.Length != 6 && s.Length != 8) return false;
            uint v;
            if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v)) return false;

            string fmt = isCssHash ? "rgb" : (colorFormat ?? "abgr").Trim().ToLowerInvariant();
            byte a = 255, r, g, b;
            if (fmt == "rgba")
            {
                if (s.Length == 8) { r = (byte)((v >> 24) & 0xFF); g = (byte)((v >> 16) & 0xFF); b = (byte)((v >> 8) & 0xFF); a = (byte)(v & 0xFF); }
                else { r = (byte)((v >> 16) & 0xFF); g = (byte)((v >> 8) & 0xFF); b = (byte)(v & 0xFF); }
            }
            else if (fmt == "rgb" || fmt == "argb")
            {
                if (s.Length == 8) { a = (byte)((v >> 24) & 0xFF); r = (byte)((v >> 16) & 0xFF); g = (byte)((v >> 8) & 0xFF); b = (byte)(v & 0xFF); }
                else { r = (byte)((v >> 16) & 0xFF); g = (byte)((v >> 8) & 0xFF); b = (byte)(v & 0xFF); }
            }
            else
            {
                if (s.Length == 8) { a = (byte)((v >> 24) & 0xFF); b = (byte)((v >> 16) & 0xFF); g = (byte)((v >> 8) & 0xFF); r = (byte)(v & 0xFF); }
                else { b = (byte)((v >> 16) & 0xFF); g = (byte)((v >> 8) & 0xFF); r = (byte)(v & 0xFF); }
            }
            color = Color.FromArgb(a, r, g, b);
            return true;
        }

        private static Dictionary<string, string> ExtractSchemeProps(string yamlText, string schemeId)
        {
            if (string.IsNullOrEmpty(yamlText) || string.IsNullOrEmpty(schemeId)) return null;
            string[] lines = yamlText.Replace("\r\n", "\n").Split('\n');
            string slashTarget = "preset_color_schemes/" + schemeId;

            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            bool inPresetRoot = false;
            int presetIndent = -1;
            bool inTarget = false;
            int targetIndent = -1;

            for (int idx = 0; idx < lines.Length; idx++)
            {
                string clean = YamlPatch.StripInlineComment(lines[idx]);
                if (string.IsNullOrWhiteSpace(clean)) continue;
                int indent = 0;
                while (indent < clean.Length && (clean[indent] == ' ' || clean[indent] == '\t')) indent++;
                string trimmed = clean.Trim();
                int colon = trimmed.IndexOf(':');
                if (colon <= 0) continue;
                string key = YamlPatch.Unquote(trimmed.Substring(0, colon).Trim());
                string val = YamlPatch.Unquote(trimmed.Substring(colon + 1).Trim());

                if (inTarget)
                {
                    if (indent > targetIndent)
                    {
                        if (!string.IsNullOrEmpty(val)) map[key] = val;
                        continue;
                    }
                    inTarget = false;
                }

                if (inPresetRoot && indent <= presetIndent)
                {
                    inPresetRoot = false;
                }

                if (string.Equals(key, "preset_color_schemes", StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(val))
                {
                    inPresetRoot = true;
                    presetIndent = indent;
                    continue;
                }
                if (string.Equals(key, slashTarget, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(val))
                {
                    inTarget = true;
                    targetIndent = indent;
                    continue;
                }
                if (inPresetRoot && string.Equals(key, schemeId, StringComparison.OrdinalIgnoreCase) && string.IsNullOrEmpty(val))
                {
                    inTarget = true;
                    targetIndent = indent;
                    continue;
                }
                string prefix = slashTarget + "/";
                if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(val))
                {
                    map[key.Substring(prefix.Length)] = val;
                }
            }
            return map.Count > 0 ? map : null;
        }

        private static Color GetSchemeColor(Dictionary<string, string> props, string key, string fmt, Color fallback)
        {
            string raw;
            Color parsed;
            if (props != null && props.TryGetValue(key, out raw) && TryParseWeaselColor(raw, fmt, out parsed))
                return parsed;
            return fallback;
        }

        public static void Refresh()
        {
            Dictionary<string, string> props = null;
            if (LocalPrefs.GetFlag("follow_skin", false))
            {
                try
                {
                    string customPath = RimePaths.GetWeaselCustomFile();
                    string customText = File.Exists(customPath) ? File.ReadAllText(customPath, RimePaths.Utf8NoBom) : "";
                    string light = YamlPatch.ReadString(customText, "style/color_scheme");
                    string dark = YamlPatch.ReadString(customText, "style/color_scheme_dark");
                    bool useDark = false;
                    if (!string.IsNullOrEmpty(dark))
                    {
                        object regVal = Registry.GetValue(
                            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                            "AppsUseLightTheme", 1);
                        useDark = regVal != null && Convert.ToInt32(regVal) == 0;
                    }
                    string id = useDark ? dark : light;
                    if (!string.IsNullOrEmpty(id))
                    {
                        props = ExtractSchemeProps(customText, id);
                        if (props == null)
                        {
                            string builtInPath = RimePaths.GetBuiltInWeaselFile();
                            if (!string.IsNullOrEmpty(builtInPath) && File.Exists(builtInPath))
                                props = ExtractSchemeProps(File.ReadAllText(builtInPath, RimePaths.Utf8NoBom), id);
                        }
                    }
                }
                catch (Exception ex) { AppLog.Write("BarAppearance.Refresh", ex); }
            }

            if (props == null)
            {
                BarMain = FromHex("#F3F5FA");
                BarPaper = Color.White;
                BarBorder = FromHex("#D3D8E6");
                BarDivider = FromHex("#DCE0EC");
                BarText = FromHex("#4C4F69");
                BarAccent = DefaultAccent;
                BarHover = FromHex("#E2E6F8");
                BarActive = FromHex("#B4BEFE");
                BarGrip = FromHex("#B5BACB");
                return;
            }

            string fmt;
            props.TryGetValue("color_format", out fmt);
            Color paper = Opaque(GetSchemeColor(props, "back_color", fmt, Color.White));
            Color text = Readable(Opaque(GetSchemeColor(props, "candidate_text_color", fmt, Ink(paper))), paper);
            Color mark = GetSchemeColor(props, "hilited_mark_color", fmt,
                GetSchemeColor(props, "hilited_candidate_back_color", fmt, DefaultAccent));
            if (mark.A == 0 || Math.Abs(Light(mark) - Light(paper)) < 0.025)
                mark = GetSchemeColor(props, "hilited_candidate_text_color", fmt, DefaultAccent);
            Color accent = Readable(Opaque(mark), paper);

            BarMain = paper;
            BarPaper = paper;
            BarText = text;
            BarAccent = accent;
            BarHover = Mix(paper, accent, 0.12);
            BarActive = Mix(paper, accent, 0.45);
            BarBorder = Mix(paper, text, 0.24);
            BarDivider = Mix(paper, text, 0.15);
            BarGrip = Mix(paper, text, 0.42);
        }

        public static Icon CreateTrayIcon(int size, bool traditional, out IntPtr hIcon)
        {
            hIcon = IntPtr.Zero;
            IntPtr loaded = IntPtr.Zero;
            try
            {
                loaded = NativeMethods.LoadImage(
                    NativeMethods.GetModuleHandle(null),
                    NativeMethods.IDI_APPLICATION,
                    NativeMethods.IMAGE_ICON,
                    size,
                    size,
                    NativeMethods.LR_DEFAULTCOLOR);
                if (loaded == IntPtr.Zero) return null;
                if (!traditional)
                {
                    hIcon = loaded;
                    loaded = IntPtr.Zero;
                    return Icon.FromHandle(hIcon);
                }
                using (Icon baseIcon = Icon.FromHandle(loaded))
                using (Bitmap bmp = baseIcon.ToBitmap())
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    int d = Math.Max(5, (int)Math.Round(size * 0.28));
                    g.FillEllipse(Brushes.White, 1, 1, d, d);
                    using (SolidBrush fill = new SolidBrush(Color.FromArgb(88, 104, 214)))
                    {
                        g.FillEllipse(fill, 2, 2, Math.Max(3, d - 2), Math.Max(3, d - 2));
                    }
                    hIcon = bmp.GetHicon();
                    return Icon.FromHandle(hIcon);
                }
            }
            catch (Exception ex)
            {
                if (hIcon != IntPtr.Zero)
                {
                    NativeMethods.DestroyIcon(hIcon);
                    hIcon = IntPtr.Zero;
                }
                AppLog.Write("BarAppearance.CreateTrayIcon", ex);
                return null;
            }
            finally
            {
                if (loaded != IntPtr.Zero) NativeMethods.DestroyIcon(loaded);
            }
        }
    }

    // Ultra-lightweight WinForms/GDI+ layered floating bar & tray daemon (loads zero WPF assemblies).
    public class StatusBarWindow : Forms.Form
    {
        private const float PadL = 10f, PadT = 6f, PadR = 10f, PadB = 12f;
        private const float CardPadX = 6f, CardPadY = 4f;
        private const float GripW = 14f, TileW = 30f, TileH = 28f, TileGap = 2f, DivAreaW = 9f;
        private const float LogicalCardW = CardPadX * 2 + GripW + TileW * 3 + TileGap * 2 + DivAreaW + TileW;
        private const float LogicalCardH = CardPadY * 2 + TileH;
        private const float LogicalW = PadL + LogicalCardW + PadR;
        private const float LogicalH = PadT + LogicalCardH + PadB;

        private readonly GameGuard _gameGuard = new GameGuard();
        private bool _isDragging;
        private NativeMethods.POINT _dragStartScreen;
        private int _winStartPxX, _winStartPxY, _winStartPxW, _winStartPxH;
        private int _hoveredTile = -2; // -2 none, -1 grip, 0 trad, 1 shape, 2 punct, 3 gear
        private int _pressedTile = -2;
        private float _dpiScale = 1f;
        private bool _cleanedUp;

        private Forms.ContextMenuStrip _ctxMenu;
        private Forms.ToolStripMenuItem _ctxOnlyWeasel;
        private Forms.ToolStripMenuItem _ctxScenes;
        private Forms.ToolTip _tip;

        private IntPtr _lastForegroundHwnd = IntPtr.Zero;
        private IntPtr _lastExternalHwnd = IntPtr.Zero;
        private ImeCheckState _lastExternalImeState = ImeCheckState.Unknown;
        private ImeCheckState _latestImeState = ImeCheckState.Unknown;
        private ImeCheckState _lastDecisiveImeState = ImeCheckState.Unknown;
        private ImeCheckState _lastGlobalTsfState = ImeCheckState.Unknown;
        private readonly Dictionary<IntPtr, ImeCheckState> _windowImeCache = new Dictionary<IntPtr, ImeCheckState>();

        private bool _isTraditional;
        private bool _isFullShape;
        private bool _isAsciiPunct;
        private volatile bool _onlyWhenWeasel;
        private volatile bool _hideFloatingBar;

        private Forms.NotifyIcon _trayIcon;
        private Forms.ContextMenuStrip _trayMenu;
        private Font _trayMenuFont;
        private Forms.ToolStripMenuItem _miTrad;
        private Forms.ToolStripMenuItem _miShape;
        private Forms.ToolStripMenuItem _miPunct;
        private Forms.ToolStripMenuItem _miScenes;
        private Forms.ToolStripMenuItem _miHideBar;
        private Forms.ToolStripMenuItem _miOnlyWeasel;
        private Icon _currentTrayIcon;
        private IntPtr _currentTrayHicon = IntPtr.Zero;
        private bool? _lastTrayIconTrad;

        private Thread _imePollThread;
        private ManualResetEvent _stopPollEvent;
        private AutoResetEvent _wakePollEvent;
        private volatile bool _oneShotImeCheck;
        private IntPtr _fgWinEventHook = IntPtr.Zero;
        private NativeMethods.WinEventDelegate _fgWinEventProc;
        private Process _managerProc;
        private Forms.Timer _trimTimer;
        private bool _positioned;

        public bool OnlyWhenWeasel
        {
            get { return _onlyWhenWeasel; }
            set
            {
                _onlyWhenWeasel = value;
                LocalPrefs.SetOnlyWhenWeasel(value);
                SyncTrayMenuState();
                WolfffIpc.Signal(WolfffIpc.SyncManagerEvent);
                WakePollThread();
                SyncVisibilityWithIme();
            }
        }

        public bool HideFloatingBar
        {
            get { return _hideFloatingBar; }
            set
            {
                _hideFloatingBar = value;
                LocalPrefs.SetHideFloatingBar(value);
                SyncTrayMenuState();
                WolfffIpc.Signal(WolfffIpc.SyncManagerEvent);
                WakePollThread();
                SyncVisibilityWithIme();
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override Forms.CreateParams CreateParams
        {
            get
            {
                Forms.CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_NOACTIVATE
                    | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        public StatusBarWindow()
        {
            Text = "Wolfff 状态栏";
            FormBorderStyle = Forms.FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = Forms.FormStartPosition.Manual;
            TopMost = true;

            BarAppearance.Refresh();
            _onlyWhenWeasel = LocalPrefs.GetOnlyWhenWeasel();
            _hideFloatingBar = LocalPrefs.GetHideFloatingBar();
            _dpiScale = ReadDpiScale();
            Size = new Size(Math.Max(1, (int)Math.Ceiling(LogicalW * _dpiScale)),
                            Math.Max(1, (int)Math.Ceiling(LogicalH * _dpiScale)));

            _tip = new Forms.ToolTip { ShowAlways = true, InitialDelay = 450, ReshowDelay = 200 };
            InitTrayIcon();
            BuildContextMenu();
            SyncToggleDisplayFromConfig(true);

            // Create the Win32 handle immediately so BeginInvoke & layered rendering work even when initially hidden.
            IntPtr unused = Handle;
            _dpiScale = ReadDpiScale();
            RenderLayered();
            EnsurePositioned();

            SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
            FormClosed += delegate { Cleanup(); };

            _trimTimer = new Forms.Timer { Interval = 3000 };
            _trimTimer.Tick += delegate
            {
                _trimTimer.Stop();
                NativeMethods.TrimProcessMemory();
            };
            _trimTimer.Start();
        }

        protected override void WndProc(ref Forms.Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE)
            {
                m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                return;
            }
            if (m.Msg == NativeMethods.WM_DPICHANGED)
            {
                int newDpi = (int)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                if (newDpi >= 96)
                {
                    _dpiScale = newDpi / 96f;
                    RenderLayered();
                }
                m.Result = IntPtr.Zero;
                return;
            }
            base.WndProc(ref m);
        }

        private float ReadDpiScale()
        {
            try
            {
                if (IsHandleCreated)
                {
                    uint dpi = NativeMethods.TryGetWindowDpi(Handle);
                    if (dpi >= 96) return dpi / 96f;
                }
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    return Math.Max(1f, g.DpiX / 96f);
                }
            }
            catch { return 1f; }
        }

        private RectangleF GetTileRect(int idx)
        {
            float s = _dpiScale;
            float x0 = (PadL + CardPadX + GripW) * s;
            float y0 = (PadT + CardPadY) * s;
            if (idx >= 0 && idx <= 2)
                return new RectangleF(x0 + idx * (TileW + TileGap) * s, y0, TileW * s, TileH * s);
            if (idx == 3)
                return new RectangleF(x0 + (TileW * 3 + TileGap * 2 + DivAreaW) * s, y0, TileW * s, TileH * s);
            return RectangleF.Empty;
        }

        private RectangleF GetCardRect()
        {
            float s = _dpiScale;
            return new RectangleF(PadL * s, PadT * s, LogicalCardW * s, LogicalCardH * s);
        }

        private int HitTest(int x, int y)
        {
            PointF pt = new PointF(x, y);
            for (int i = 0; i < 4; i++)
            {
                if (GetTileRect(i).Contains(pt)) return i;
            }
            return GetCardRect().Contains(pt) ? -1 : -2;
        }

        private static string GetTileTooltip(int idx)
        {
            if (idx == 0) return "切换简体 / 繁体 (Ctrl+Shift+4)";
            if (idx == 1) return "切换半角 / 全角 (Ctrl+Shift+5)";
            if (idx == 2) return "切换中文 / 英文标点 (Ctrl+Shift+3)";
            if (idx == 3) return "设置";
            if (idx == -1) return "按住拖动 Wolfff 状态栏（右键打开快捷菜单）";
            return "";
        }

        protected override void OnMouseMove(Forms.MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isDragging)
            {
                NativeMethods.POINT cur;
                NativeMethods.GetCursorPos(out cur);
                int pxX = _winStartPxX + (cur.X - _dragStartScreen.X);
                int pxY = _winStartPxY + (cur.Y - _dragStartScreen.Y);
                ClampPixelIntoVirtualScreen(ref pxX, ref pxY, _winStartPxW, _winStartPxH);
                NativeMethods.MoveWindowPixelPos(Handle, pxX, pxY);
                return;
            }
            int hit = HitTest(e.X, e.Y);
            if (hit != _hoveredTile)
            {
                _hoveredTile = hit;
                Cursor = (hit >= 0) ? Forms.Cursors.Hand : (hit == -1 ? Forms.Cursors.SizeAll : Forms.Cursors.Default);
                _tip.SetToolTip(this, GetTileTooltip(hit));
                RenderLayered();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoveredTile != -2 || _pressedTile != -2)
            {
                _hoveredTile = -2;
                _pressedTile = -2;
                RenderLayered();
            }
        }

        protected override void OnMouseDown(Forms.MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == Forms.MouseButtons.Right) return;
            if (e.Button != Forms.MouseButtons.Left) return;

            int hit = HitTest(e.X, e.Y);
            if (hit >= 0)
            {
                _pressedTile = hit;
                RenderLayered();
                return;
            }
            if (hit == -1)
            {
                _isDragging = true;
                NativeMethods.GetCursorPos(out _dragStartScreen);
                NativeMethods.RECT rc;
                if (NativeMethods.GetWindowRect(Handle, out rc))
                {
                    _winStartPxX = rc.Left;
                    _winStartPxY = rc.Top;
                    _winStartPxW = Math.Max(1, rc.Right - rc.Left);
                    _winStartPxH = Math.Max(1, rc.Bottom - rc.Top);
                }
                else
                {
                    _winStartPxX = Left;
                    _winStartPxY = Top;
                    _winStartPxW = Width;
                    _winStartPxH = Height;
                }
                Capture = true;
            }
        }

        protected override void OnMouseUp(Forms.MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == Forms.MouseButtons.Right)
            {
                if (_hoveredTile != -2 || _pressedTile != -2)
                {
                    _hoveredTile = -2;
                    _pressedTile = -2;
                    RenderLayered();
                }
                if (_ctxMenu != null) _ctxMenu.Show(Forms.Cursor.Position);
                return;
            }
            if (e.Button != Forms.MouseButtons.Left) return;

            if (_isDragging)
            {
                _isDragging = false;
                Capture = false;
                SaveCurrentPixelPos();
                return;
            }
            int pressed = _pressedTile;
            _pressedTile = -2;
            int hit = HitTest(e.X, e.Y);
            _hoveredTile = hit;
            RenderLayered();

            if (pressed >= 0 && pressed == hit)
            {
                if (pressed == 0) ToggleTraditional(false);
                else if (pressed == 1) ToggleFullShape(false);
                else if (pressed == 2) TogglePunct(false);
                else if (pressed == 3) OpenManager();
            }
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (_isDragging && !Capture)
            {
                _isDragging = false;
                SaveCurrentPixelPos();
            }
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
            if (d <= 0.5f)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void DrawGear(Graphics g, RectangleF tile, Color color, float s)
        {
            float cx = tile.X + tile.Width * 0.5f;
            float cy = tile.Y + tile.Height * 0.5f;
            float outerR = 6.4f * s;
            float innerR = 4.6f * s;
            float holeR = 2.2f * s;
            int teeth = 8;

            using (GraphicsPath path = new GraphicsPath { FillMode = FillMode.Alternate })
            {
                PointF[] pts = new PointF[teeth * 4];
                for (int i = 0; i < teeth; i++)
                {
                    double baseA = i * (2.0 * Math.PI / teeth);
                    double step = Math.PI / teeth;
                    double a0 = baseA - step * 0.42;
                    double a1 = baseA - step * 0.22;
                    double a2 = baseA + step * 0.22;
                    double a3 = baseA + step * 0.42;
                    pts[i * 4 + 0] = new PointF(cx + (float)(Math.Cos(a0) * innerR), cy + (float)(Math.Sin(a0) * innerR));
                    pts[i * 4 + 1] = new PointF(cx + (float)(Math.Cos(a1) * outerR), cy + (float)(Math.Sin(a1) * outerR));
                    pts[i * 4 + 2] = new PointF(cx + (float)(Math.Cos(a2) * outerR), cy + (float)(Math.Sin(a2) * outerR));
                    pts[i * 4 + 3] = new PointF(cx + (float)(Math.Cos(a3) * innerR), cy + (float)(Math.Sin(a3) * innerR));
                }
                path.AddPolygon(pts);
                path.AddEllipse(cx - holeR, cy - holeR, holeR * 2f, holeR * 2f);
                using (SolidBrush br = new SolidBrush(color))
                {
                    g.FillPath(br, path);
                }
            }
        }

        private void RenderLayered()
        {
            if (IsDisposed || !IsHandleCreated) return;
            float s = _dpiScale;
            int w = Math.Max(1, (int)Math.Ceiling(LogicalW * s));
            int h = Math.Max(1, (int)Math.Ceiling(LogicalH * s));
            if (Width != w || Height != h) Size = new Size(w, h);

            using (Bitmap bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    RectangleF card = GetCardRect();
                    // Soft 3-layer alpha drop shadow (zero WPF GPU shader overhead).
                    for (int pass = 3; pass >= 1; pass--)
                    {
                        float spread = pass * 1.6f * s;
                        float dy = (1.5f + pass * 0.9f) * s;
                        RectangleF sr = new RectangleF(card.X - spread * 0.5f, card.Y + dy - spread * 0.25f,
                            card.Width + spread, card.Height + spread * 0.65f);
                        int alpha = pass == 3 ? 12 : pass == 2 ? 20 : 28;
                        using (GraphicsPath sp = RoundedRect(sr, (8f + pass * 1.1f) * s))
                        using (SolidBrush sb = new SolidBrush(Color.FromArgb(alpha, BarAppearance.ShadowColor)))
                            g.FillPath(sb, sp);
                    }

                    using (GraphicsPath cardPath = RoundedRect(card, 8f * s))
                    using (SolidBrush fill = new SolidBrush(BarAppearance.BarMain))
                    using (Pen border = new Pen(BarAppearance.BarBorder, Math.Max(1f, s)))
                    {
                        g.FillPath(fill, cardPath);
                        g.DrawPath(border, cardPath);
                    }

                    // 6 grip dots (3x2)
                    float gx0 = (PadL + CardPadX + 3f) * s;
                    float gy0 = (PadT + CardPadY + 7f) * s;
                    float dotD = 2.4f * s;
                    using (SolidBrush gripBr = new SolidBrush(BarAppearance.BarGrip))
                    {
                        for (int r = 0; r < 3; r++)
                        {
                            for (int c = 0; c < 2; c++)
                            {
                                g.FillEllipse(gripBr, gx0 + c * 4.5f * s, gy0 + r * 4.8f * s, dotD, dotD);
                            }
                        }
                    }

                    string[] labels = { _isTraditional ? "繁" : "简", _isFullShape ? "全" : "半", _isAsciiPunct ? "." : "。" };
                    bool[] active = { _isTraditional, _isFullShape, _isAsciiPunct };
                    using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    using (Font pxNormal = new Font("Microsoft YaHei UI", 14f * s, FontStyle.Regular, GraphicsUnit.Pixel))
                    using (Font pxBold = new Font("Microsoft YaHei UI", 14f * s, FontStyle.Bold, GraphicsUnit.Pixel))
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            RectangleF tile = GetTileRect(i);
                            if (_pressedTile == i || _hoveredTile == i)
                            {
                                using (GraphicsPath tp = RoundedRect(tile, 6f * s))
                                using (SolidBrush tb = new SolidBrush(_pressedTile == i ? BarAppearance.BarActive : BarAppearance.BarHover))
                                    g.FillPath(tb, tp);
                            }
                            RectangleF textRect = tile;
                            if (i == 2 && !_isAsciiPunct) textRect.Offset(3f * s, -2f * s);
                            else textRect.Offset(0, -1f * s);
                            using (SolidBrush txtBr = new SolidBrush(active[i] ? BarAppearance.BarAccent : BarAppearance.BarText))
                                g.DrawString(labels[i], active[i] ? pxBold : pxNormal, txtBr, textRect, sf);

                            if (active[i])
                            {
                                RectangleF ind = new RectangleF(tile.X + (tile.Width - 12f * s) * 0.5f,
                                    tile.Bottom - 4.2f * s, 12f * s, 2.2f * s);
                                using (GraphicsPath ip = RoundedRect(ind, 1.1f * s))
                                using (SolidBrush ib = new SolidBrush(BarAppearance.BarAccent))
                                    g.FillPath(ib, ip);
                            }
                        }
                    }

                    // Divider
                    float divX = (PadL + CardPadX + GripW + TileW * 3 + TileGap * 2 + 4f) * s;
                    float divY = (PadT + CardPadY + (TileH - 16f) * 0.5f) * s;
                    using (SolidBrush divBr = new SolidBrush(BarAppearance.BarDivider))
                        g.FillRectangle(divBr, divX, divY, Math.Max(1f, s), 16f * s);

                    // Gear tile
                    RectangleF gearTile = GetTileRect(3);
                    if (_pressedTile == 3 || _hoveredTile == 3)
                    {
                        using (GraphicsPath gp = RoundedRect(gearTile, 6f * s))
                        using (SolidBrush gb = new SolidBrush(_pressedTile == 3 ? BarAppearance.BarActive : BarAppearance.BarHover))
                            g.FillPath(gb, gp);
                    }
                    DrawGear(g, gearTile, _hoveredTile == 3 ? BarAppearance.BarAccent : BarAppearance.BarText, s);
                }

                ApplyLayeredBitmap(bmp);
            }
        }

        private void ApplyLayeredBitmap(Bitmap bmp)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);
                NativeMethods.RECT rc;
                int dstX = Left, dstY = Top;
                if (NativeMethods.GetWindowRect(Handle, out rc))
                {
                    dstX = rc.Left;
                    dstY = rc.Top;
                }
                NativeMethods.SIZE size = new NativeMethods.SIZE { cx = bmp.Width, cy = bmp.Height };
                NativeMethods.POINT srcPt = new NativeMethods.POINT { X = 0, Y = 0 };
                NativeMethods.POINT dstPt = new NativeMethods.POINT { X = dstX, Y = dstY };
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION
                {
                    BlendOp = NativeMethods.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = NativeMethods.AC_SRC_ALPHA
                };
                NativeMethods.UpdateLayeredWindow(Handle, screenDc, ref dstPt, ref size, memDc, ref srcPt, 0, ref blend, NativeMethods.ULW_ALPHA);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
        {
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Color) return;
            ImeWatcher.ResetTraySearchBackoff();
            if (LocalPrefs.GetFlag("follow_skin", false) && !IsDisposed && IsHandleCreated)
            {
                BeginInvoke(new Action(delegate
                {
                    BarAppearance.Refresh();
                    RenderLayered();
                }));
            }
        }

        private void OnDisplaySettingsChanged(object sender, EventArgs e)
        {
            ImeWatcher.ResetTraySearchBackoff();
            if (!IsDisposed && IsHandleCreated)
            {
                BeginInvoke(new Action(delegate
                {
                    _dpiScale = ReadDpiScale();
                    RenderLayered();
                    EnsurePositioned();
                }));
            }
        }

        private void WakePollThread()
        {
            AutoResetEvent ev = _wakePollEvent;
            if (ev != null)
            {
                try { ev.Set(); } catch { }
            }
        }

        internal void HandleReloadBarSignal()
        {
            LocalPrefs.InvalidateCache();
            _onlyWhenWeasel = LocalPrefs.GetOnlyWhenWeasel();
            _hideFloatingBar = LocalPrefs.GetHideFloatingBar();
            _gameGuard.Enabled = LocalPrefs.GetFlag("game_guard", true);
            BarAppearance.Refresh();
            SyncToggleDisplayFromConfig(false);
            WakePollThread();
            SyncVisibilityWithIme();
        }

        internal void TryStopForBuild()
        {
            if (RimePaths.IsDeploying || WolfffIpc.IsSignaled(WolfffIpc.ManagerDirtyEvent)) return;
            RequestExit();
        }

        public void RequestExit()
        {
            if (WolfffIpc.IsSignaled(WolfffIpc.ManagerDirtyEvent))
            {
                WolfffIpc.Signal(WolfffIpc.FocusManagerEvent);
                ShowTrayBalloon("Wolfff", "设置窗口有未保存修改，请先处理后再退出。", Forms.ToolTipIcon.Warning);
                return;
            }
            if (_managerProc != null)
            {
                try
                {
                    if (!_managerProc.HasExited)
                        WolfffIpc.Signal(WolfffIpc.StopPrefix + _managerProc.Id);
                }
                catch { }
            }
            Cleanup();
            Forms.Application.Exit();
        }

        public void Cleanup()
        {
            if (_cleanedUp) return;
            _cleanedUp = true;
            _gameGuard.Enabled = false;
            if (_trimTimer != null)
            {
                _trimTimer.Stop();
                _trimTimer.Dispose();
                _trimTimer = null;
            }
            if (_fgWinEventHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWinEvent(_fgWinEventHook);
                _fgWinEventHook = IntPtr.Zero;
            }
            _fgWinEventProc = null;
            if (_stopPollEvent != null)
            {
                try { _stopPollEvent.Set(); } catch { }
            }
            if (_imePollThread != null)
            {
                try { _imePollThread.Join(600); } catch { }
                _imePollThread = null;
            }
            if (_stopPollEvent != null)
            {
                try { _stopPollEvent.Dispose(); } catch { }
                _stopPollEvent = null;
            }
            if (_wakePollEvent != null)
            {
                try { _wakePollEvent.Dispose(); } catch { }
                _wakePollEvent = null;
            }
            _gameGuard.Clear();
            SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
            SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
            if (_ctxMenu != null)
            {
                _ctxMenu.Dispose();
                _ctxMenu = null;
            }
            if (_tip != null)
            {
                _tip.Dispose();
                _tip = null;
            }
            if (_managerProc != null)
            {
                try { _managerProc.Dispose(); } catch { }
                _managerProc = null;
            }
            DisposeTrayIcon();
            ImeWatcher.Dispose();
        }

        private void StyleMenuStrip(Forms.ToolStripDropDownMenu menu)
        {
            if (menu == null) return;
            menu.Font = _trayMenuFont;
            menu.BackColor = Color.FromArgb(250, 251, 253);
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = true;
            menu.ShowItemToolTips = true;
        }

        private void InitTrayIcon()
        {
            _trayMenu = new Forms.ContextMenuStrip();
            _trayMenuFont = new Font("Microsoft YaHei UI", 9.5f);
            StyleMenuStrip(_trayMenu);

            _miTrad = new Forms.ToolStripMenuItem("繁体模式 (Ctrl+Shift+4)");
            _miTrad.Click += delegate { ToggleTraditional(true); };
            _miShape = new Forms.ToolStripMenuItem("全角模式 (Ctrl+Shift+5)");
            _miShape.Click += delegate { ToggleFullShape(true); };
            _miPunct = new Forms.ToolStripMenuItem("英文标点 (Ctrl+Shift+3)");
            _miPunct.Click += delegate { TogglePunct(true); };
            _miScenes = new Forms.ToolStripMenuItem("切换场景模式");
            StyleMenuStrip(_miScenes.DropDown as Forms.ToolStripDropDownMenu);
            PopulateScenesSubmenu(_miScenes);

            _miHideBar = new Forms.ToolStripMenuItem("隐藏悬浮状态栏（仅托盘）");
            _miHideBar.Click += delegate { HideFloatingBar = !_hideFloatingBar; };
            _miOnlyWeasel = new Forms.ToolStripMenuItem("仅在使用小狼毫时显示");
            _miOnlyWeasel.Click += delegate { OnlyWhenWeasel = !_onlyWhenWeasel; };

            Forms.ToolStripMenuItem miMgr = new Forms.ToolStripMenuItem("设置...");
            miMgr.Click += delegate { OpenManager(); };
            Forms.ToolStripMenuItem miDeploy = new Forms.ToolStripMenuItem("一键重新部署");
            miDeploy.Click += delegate { DeployWithBalloon(); };
            Forms.ToolStripMenuItem miWeasel = new Forms.ToolStripMenuItem("打开小狼毫输入法设定");
            miWeasel.Click += delegate { RimePaths.OpenWeaselSettings(); };
            Forms.ToolStripMenuItem miFolder = new Forms.ToolStripMenuItem("打开用户文件夹");
            miFolder.Click += delegate { RimePaths.OpenUserFolder(); };
            Forms.ToolStripMenuItem miReset = new Forms.ToolStripMenuItem("重置状态显示（简 / 半 / 。）");
            miReset.Click += delegate { ResetToggleDisplay(); };
            Forms.ToolStripMenuItem miExit = new Forms.ToolStripMenuItem("退出 Wolfff");
            miExit.Click += delegate { RequestExit(); };

            _trayMenu.Items.Add(_miTrad);
            _trayMenu.Items.Add(_miShape);
            _trayMenu.Items.Add(_miPunct);
            _trayMenu.Items.Add(new Forms.ToolStripSeparator());
            _trayMenu.Items.Add(_miScenes);
            _trayMenu.Items.Add(new Forms.ToolStripSeparator());
            _trayMenu.Items.Add(_miHideBar);
            _trayMenu.Items.Add(_miOnlyWeasel);
            _trayMenu.Items.Add(new Forms.ToolStripSeparator());
            _trayMenu.Items.Add(miMgr);
            _trayMenu.Items.Add(miDeploy);
            _trayMenu.Items.Add(miWeasel);
            _trayMenu.Items.Add(miFolder);
            _trayMenu.Items.Add(miReset);
            _trayMenu.Items.Add(new Forms.ToolStripSeparator());
            _trayMenu.Items.Add(miExit);
            _trayMenu.Opening += delegate
            {
                LocalPrefs.InvalidateCache();
                PopulateScenesSubmenu(_miScenes);
                if (_onlyWhenWeasel && _hideFloatingBar)
                {
                    _oneShotImeCheck = true;
                    WakePollThread();
                }
            };

            _trayIcon = new Forms.NotifyIcon();
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.MouseClick += delegate(object s, Forms.MouseEventArgs e)
            {
                if (e.Button == Forms.MouseButtons.Left) OpenManager();
            };
            SyncTrayMenuState();
            _trayIcon.Visible = true;
        }

        private void BuildContextMenu()
        {
            _ctxMenu = new Forms.ContextMenuStrip();
            StyleMenuStrip(_ctxMenu);

            _ctxScenes = new Forms.ToolStripMenuItem("切换场景模式");
            StyleMenuStrip(_ctxScenes.DropDown as Forms.ToolStripDropDownMenu);
            PopulateScenesSubmenu(_ctxScenes);

            _ctxOnlyWeasel = new Forms.ToolStripMenuItem("仅在使用小狼毫时显示") { Checked = _onlyWhenWeasel };
            _ctxOnlyWeasel.Click += delegate { OnlyWhenWeasel = !_onlyWhenWeasel; };

            Forms.ToolStripMenuItem miMgr = new Forms.ToolStripMenuItem("设置...");
            miMgr.Click += delegate { OpenManager(); };
            Forms.ToolStripMenuItem miDeploy = new Forms.ToolStripMenuItem("一键重新部署");
            miDeploy.Click += delegate { DeployWithBalloon(); };
            Forms.ToolStripMenuItem miHide = new Forms.ToolStripMenuItem("隐藏悬浮栏（仅保留托盘菜单）");
            miHide.Click += delegate { HideFloatingBar = true; };
            Forms.ToolStripMenuItem miWeasel = new Forms.ToolStripMenuItem("打开小狼毫输入法设定");
            miWeasel.Click += delegate { RimePaths.OpenWeaselSettings(); };
            Forms.ToolStripMenuItem miFolder = new Forms.ToolStripMenuItem("打开用户文件夹");
            miFolder.Click += delegate { RimePaths.OpenUserFolder(); };
            Forms.ToolStripMenuItem miReset = new Forms.ToolStripMenuItem("重置状态栏按钮显示（简 / 半 / 。）");
            miReset.Click += delegate { ResetToggleDisplay(); };
            Forms.ToolStripMenuItem miExit = new Forms.ToolStripMenuItem("退出 Wolfff");
            miExit.Click += delegate { RequestExit(); };

            _ctxMenu.Items.Add(miMgr);
            _ctxMenu.Items.Add(_ctxScenes);
            _ctxMenu.Items.Add(miDeploy);
            _ctxMenu.Items.Add(new Forms.ToolStripSeparator());
            _ctxMenu.Items.Add(miHide);
            _ctxMenu.Items.Add(_ctxOnlyWeasel);
            _ctxMenu.Items.Add(new Forms.ToolStripSeparator());
            _ctxMenu.Items.Add(miWeasel);
            _ctxMenu.Items.Add(miFolder);
            _ctxMenu.Items.Add(miReset);
            _ctxMenu.Items.Add(new Forms.ToolStripSeparator());
            _ctxMenu.Items.Add(miExit);
            _ctxMenu.Opening += delegate
            {
                LocalPrefs.InvalidateCache();
                PopulateScenesSubmenu(_ctxScenes);
            };
            _ctxMenu.Closed += delegate
            {
                if (!IsDisposed && IsHandleCreated)
                    BeginInvoke(new Action(SyncVisibilityWithIme));
            };
        }

        private void DisposeTrayIcon()
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Icon = null;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_trayMenu != null)
            {
                _trayMenu.Dispose();
                _trayMenu = null;
            }
            if (_trayMenuFont != null)
            {
                _trayMenuFont.Dispose();
                _trayMenuFont = null;
            }
            ReleaseCurrentTrayIcon();
        }

        private void ReleaseCurrentTrayIcon()
        {
            if (_currentTrayIcon != null)
            {
                _currentTrayIcon.Dispose();
                _currentTrayIcon = null;
            }
            if (_currentTrayHicon != IntPtr.Zero)
            {
                NativeMethods.DestroyIcon(_currentTrayHicon);
                _currentTrayHicon = IntPtr.Zero;
            }
        }

        private void UpdateTrayBadgeIcon()
        {
            if (_trayIcon == null) return;
            if (_lastTrayIconTrad.HasValue && _lastTrayIconTrad.Value == _isTraditional && _currentTrayIcon != null) return;
            try
            {
                int traySize = Math.Max(16, Math.Min(64, Forms.SystemInformation.SmallIconSize.Width));
                IntPtr wolfHicon;
                Icon wolfIcon = BarAppearance.CreateTrayIcon(traySize, _isTraditional, out wolfHicon);
                if (wolfIcon != null)
                {
                    try { _trayIcon.Icon = wolfIcon; }
                    catch
                    {
                        wolfIcon.Dispose();
                        if (wolfHicon != IntPtr.Zero) NativeMethods.DestroyIcon(wolfHicon);
                        throw;
                    }
                    ReleaseCurrentTrayIcon();
                    _currentTrayIcon = wolfIcon;
                    _currentTrayHicon = wolfHicon;
                    _lastTrayIconTrad = _isTraditional;
                    return;
                }
                _trayIcon.Icon = SystemIcons.Application;
                ReleaseCurrentTrayIcon();
                _lastTrayIconTrad = _isTraditional;
            }
            catch (Exception ex) { AppLog.Write("StatusBarWindow.UpdateTrayBadgeIcon", ex); }
        }

        private void SyncTrayMenuState()
        {
            if (_miTrad != null) _miTrad.Checked = _isTraditional;
            if (_miShape != null) _miShape.Checked = _isFullShape;
            if (_miPunct != null) _miPunct.Checked = _isAsciiPunct;
            if (_miHideBar != null) _miHideBar.Checked = _hideFloatingBar;
            if (_miOnlyWeasel != null) _miOnlyWeasel.Checked = _onlyWhenWeasel;
            if (_ctxOnlyWeasel != null) _ctxOnlyWeasel.Checked = _onlyWhenWeasel;
            if (_trayIcon != null)
            {
                string tip = string.Format("Wolfff · {0} / {1} / {2}",
                    _isTraditional ? "繁" : "简",
                    _isFullShape ? "全" : "半",
                    _isAsciiPunct ? "." : "。");
                _trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            }
            UpdateTrayBadgeIcon();
        }

        public void ShowTrayBalloon(string title, string text, Forms.ToolTipIcon icon)
        {
            try
            {
                if (_trayIcon != null && _trayIcon.Visible)
                    _trayIcon.ShowBalloonTip(2200, title, text, icon);
            }
            catch { }
        }

        public void DeployWithBalloon()
        {
            DeployWithBalloon(null, null);
        }

        public void DeployWithBalloon(string startMsg, string doneMsg)
        {
            if (RimePaths.IsDeploying)
            {
                ShowTrayBalloon("Wolfff 部署", "正在部署中，请稍候...", Forms.ToolTipIcon.Info);
                return;
            }
            ShowTrayBalloon("Wolfff 部署", startMsg ?? "正在重新部署，请稍候...", Forms.ToolTipIcon.Info);
            RimePaths.QueueDeploy(delegate(bool ok, string err)
            {
                if (!IsDisposed && IsHandleCreated)
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (ok)
                        {
                            BarAppearance.Refresh();
                            SyncToggleDisplayFromConfig(false);
                            RenderLayered();
                            ShowTrayBalloon("Wolfff 部署", doneMsg ?? "✓ 重新部署完成，配置已生效。", Forms.ToolTipIcon.Info);
                        }
                        else
                        {
                            ShowTrayBalloon("Wolfff 部署失败", err ?? "未知错误", Forms.ToolTipIcon.Error);
                        }
                    }));
                }
            });
        }

        private void ApplyToggleDisplay(bool trad, bool fullShape, bool asciiPunct)
        {
            _isTraditional = trad;
            _isFullShape = fullShape;
            _isAsciiPunct = asciiPunct;
            RenderLayered();
            SyncTrayMenuState();
        }

        internal void SyncToggleDisplayFromConfig(bool resetUnfixed)
        {
            bool trad = resetUnfixed ? false : _isTraditional;
            bool shape = resetUnfixed ? false : _isFullShape;
            bool punct = resetUnfixed ? false : _isAsciiPunct;
            try
            {
                InputConfig cfg = new InputConfig(RimePaths.GetRimeUserDir());
                if (cfg.Profile.Traditional == "1") trad = true;
                else if (cfg.Profile.Traditional == "0") trad = false;
                if (cfg.Profile.FullShape == "1") shape = true;
                else if (cfg.Profile.FullShape == "0") shape = false;
                if (cfg.Profile.Punct == "1") punct = true;
                else if (cfg.Profile.Punct == "0") punct = false;
            }
            catch (Exception ex) { AppLog.Write("StatusBarWindow.SyncToggleDisplayFromConfig", ex); }
            ApplyToggleDisplay(trad, shape, punct);
        }

        private void ResetToggleDisplay()
        {
            SyncToggleDisplayFromConfig(true);
        }

        private static InputConfig TryReadCurrentInputConfig()
        {
            try { return new InputConfig(RimePaths.GetRimeUserDir()); }
            catch { return null; }
        }

        private void PopulateScenesSubmenu(Forms.ToolStripMenuItem parent)
        {
            if (parent == null) return;
            parent.DropDownItems.Clear();
            List<ScenePreset> scenes = SceneStore.Load();
            if (scenes.Count == 0)
            {
                parent.DropDownItems.Add(new Forms.ToolStripMenuItem("（暂无场景，请在设置中新建）") { Enabled = false });
                return;
            }
            InputConfig cfg = TryReadCurrentInputConfig();
            foreach (ScenePreset scene in scenes)
            {
                ScenePreset captured = scene;
                bool active = cfg != null && captured.Profile != null
                    && cfg.Profile.EqualsProfile(captured.Profile, cfg.CanEditCommaPage, cfg.CanEditKaomoji);
                Forms.ToolStripMenuItem item = new Forms.ToolStripMenuItem((captured.Name ?? "").Replace("&", "&&"))
                {
                    Checked = active,
                    ToolTipText = captured.DisplayCaption
                };
                item.Click += delegate { SwitchSceneFromShell(captured); };
                parent.DropDownItems.Add(item);
            }
        }

        private void SwitchSceneFromShell(ScenePreset scene)
        {
            if (scene == null || scene.Profile == null) return;
            if (RimePaths.IsDeploying)
            {
                ShowTrayBalloon("Wolfff 场景切换", "正在部署中，请稍候...", Forms.ToolTipIcon.Info);
                return;
            }
            if (WolfffIpc.IsSignaled(WolfffIpc.ManagerDirtyEvent))
            {
                ShowTrayBalloon("Wolfff 场景切换", "设置窗口有未保存修改，请先在设置窗口中保存或放弃后再切换场景。", Forms.ToolTipIcon.Warning);
                WolfffIpc.Signal(WolfffIpc.FocusManagerEvent);
                return;
            }
            try
            {
                bool changed = InputConfig.ApplySceneToDisk(RimePaths.GetRimeUserDir(), scene);
                WolfffIpc.Signal(WolfffIpc.SyncManagerEvent);
                if (!changed)
                {
                    SyncToggleDisplayFromConfig(false);
                    ShowTrayBalloon("Wolfff 场景模式", "当前配置已与场景「" + scene.Name + "」一致。", Forms.ToolTipIcon.Info);
                    return;
                }
                DeployWithBalloon("已切换至场景「" + scene.Name + "」，正在重新部署...",
                    "✓ 已切换至场景「" + scene.Name + "」并完成重新部署。");
            }
            catch (Exception ex)
            {
                AppLog.Write("StatusBarWindow.SwitchSceneFromShell", ex);
                ShowTrayBalloon("Wolfff 场景切换失败", ex.Message, Forms.ToolTipIcon.Error);
            }
        }

        private void SendToggleToTarget(ushort vkKey, bool fromTray, Action onSuccess)
        {
            if (!fromTray)
            {
                if (ImeWatcher.IsForegroundOwnedByCurrentProcess())
                {
                    ShowTrayBalloon("Wolfff", "请先点击要输入的目标窗口，再切换模式。", Forms.ToolTipIcon.Info);
                    return;
                }
                if (_onlyWhenWeasel && _latestImeState == ImeCheckState.NotWeasel)
                {
                    ShowTrayBalloon("Wolfff", "当前窗口不是小狼毫输入法，未发送切换键。", Forms.ToolTipIcon.Warning);
                    return;
                }
                if (NativeMethods.SendCtrlShiftKey(vkKey) && onSuccess != null) onSuccess();
                return;
            }

            IntPtr target = _lastExternalHwnd;
            if (target == IntPtr.Zero || !NativeMethods.IsWindow(target))
            {
                ShowTrayBalloon("Wolfff", "未检测到上一个输入窗口，请先点击要打字的窗口。", Forms.ToolTipIcon.Info);
                return;
            }
            if (_onlyWhenWeasel && _lastExternalImeState == ImeCheckState.NotWeasel)
            {
                ShowTrayBalloon("Wolfff", "上一个输入窗口不是小狼毫输入法，未发送切换键。", Forms.ToolTipIcon.Warning);
                return;
            }

            NativeMethods.SetForegroundWindow(target);
            Forms.Timer delay = new Forms.Timer { Interval = 65 };
            delay.Tick += delegate
            {
                delay.Stop();
                delay.Dispose();
                if (IsDisposed) return;
                IntPtr curFg = NativeMethods.GetForegroundWindow();
                if (curFg != target && ImeWatcher.IsShellOrOwnWindow(curFg))
                {
                    ShowTrayBalloon("Wolfff", "无法切回目标窗口焦点（可能为管理员窗口），请直接按快捷键或点悬浮栏。", Forms.ToolTipIcon.Warning);
                    return;
                }
                if (NativeMethods.SendCtrlShiftKey(vkKey) && onSuccess != null) onSuccess();
            };
            delay.Start();
        }

        private void ToggleTraditional(bool fromTray)
        {
            SendToggleToTarget(NativeMethods.VK_4, fromTray, delegate
            {
                ApplyToggleDisplay(!_isTraditional, _isFullShape, _isAsciiPunct);
            });
        }

        private void ToggleFullShape(bool fromTray)
        {
            SendToggleToTarget(NativeMethods.VK_5, fromTray, delegate
            {
                ApplyToggleDisplay(_isTraditional, !_isFullShape, _isAsciiPunct);
            });
        }

        private void TogglePunct(bool fromTray)
        {
            SendToggleToTarget(NativeMethods.VK_3, fromTray, delegate
            {
                ApplyToggleDisplay(_isTraditional, _isFullShape, !_isAsciiPunct);
            });
        }

        public void StartMonitoring()
        {
            EnsurePositioned();
            if (_imePollThread != null) return;

            _stopPollEvent = new ManualResetEvent(false);
            _wakePollEvent = new AutoResetEvent(false);
            if (_fgWinEventHook == IntPtr.Zero)
            {
                _fgWinEventProc = OnForegroundWindowChanged;
                _fgWinEventHook = NativeMethods.SetWinEventHook(
                    NativeMethods.EVENT_SYSTEM_FOREGROUND,
                    NativeMethods.EVENT_SYSTEM_FOREGROUND,
                    IntPtr.Zero,
                    _fgWinEventProc,
                    0,
                    0,
                    NativeMethods.WINEVENT_OUTOFCONTEXT);
            }
            _imePollThread = new Thread(new ThreadStart(ImePollLoop));
            _imePollThread.IsBackground = true;
            _imePollThread.SetApartmentState(ApartmentState.MTA);
            _imePollThread.Start();
        }

        private void OnForegroundWindowChanged(IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            WakePollThread();
        }

        private void ImePollLoop()
        {
            bool firstRun = true;
            bool prevNeedCheck = false;
            bool prevImeDisabled = false;
            bool fgSettle = false;
            int gamePoll = 0;
            ImeCheckState prevState = ImeCheckState.Unknown;
            IntPtr prevFg = IntPtr.Zero;
            WaitHandle[] waitHandles = new WaitHandle[] { _stopPollEvent, _wakePollEvent };

            while (true)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                bool fgChanged = fg != prevFg;
                bool isExternal = !ImeWatcher.IsShellOrOwnWindow(fg);
                bool playing = _gameGuard.Update(fg, isExternal);
                bool oneShot = _oneShotImeCheck;
                if (oneShot) _oneShotImeCheck = false;
                bool needImeCheck = _onlyWhenWeasel && (!_hideFloatingBar || oneShot);
                if (!playing || fgChanged || prevNeedCheck != needImeCheck) gamePoll = 0;
                bool reuse = playing && !oneShot && gamePoll++ % 5 != 0;
                bool imeDisabled = prevImeDisabled;
                ImeCheckState bgState;
                if (!_onlyWhenWeasel)
                {
                    bgState = ImeCheckState.Weasel;
                    imeDisabled = false;
                }
                else if (!needImeCheck)
                {
                    bgState = ImeCheckState.Unknown;
                    imeDisabled = false;
                }
                else if (reuse)
                {
                    bgState = prevState;
                }
                else
                {
                    bgState = ImeWatcher.CheckWeaselBackground(out imeDisabled);
                }

                if (fgChanged) fgSettle = true;
                else if (fgSettle) fgSettle = false;

                bool needTsfPoll = needImeCheck && bgState == ImeCheckState.Unknown && !reuse && !ImeWatcher.IsPerWindowImeEnabled();
                if (firstRun || oneShot || needImeCheck != prevNeedCheck || bgState != prevState
                    || imeDisabled != prevImeDisabled || fgChanged || needTsfPoll)
                {
                    firstRun = false;
                    prevNeedCheck = needImeCheck;
                    prevState = bgState;
                    prevImeDisabled = imeDisabled;
                    prevFg = fg;

                    if (!IsDisposed && IsHandleCreated)
                    {
                        ImeCheckState capturedState = bgState;
                        IntPtr capturedFg = fg;
                        bool capturedExternal = isExternal;
                        bool capturedNeedCheck = needImeCheck;
                        bool capturedOneShot = oneShot;
                        bool capturedDisabled = imeDisabled;
                        bool capturedSettled = !fgChanged;
                        try
                        {
                            BeginInvoke(new Action(delegate
                            {
                                ApplyPollResult(capturedState, capturedFg, capturedExternal, capturedNeedCheck, capturedOneShot, capturedDisabled, capturedSettled);
                            }));
                        }
                        catch { }
                    }
                }

                int intervalMs;
                if (fgSettle && needImeCheck) intervalMs = 120;
                else if (playing) intervalMs = 150;
                else if (ImeWatcher.GetIdleMilliseconds() > 5000) intervalMs = 2000;
                else if (_hideFloatingBar || !_onlyWhenWeasel) intervalMs = 1000;
                else intervalMs = 300;

                try
                {
                    int idx = WaitHandle.WaitAny(waitHandles, intervalMs);
                    if (idx == 0) break;
                }
                catch (ObjectDisposedException) { break; }
            }
        }

        private void RecordWindowIme(IntPtr hwnd, ImeCheckState state)
        {
            if (hwnd == IntPtr.Zero || state == ImeCheckState.Unknown) return;
            _windowImeCache[hwnd] = state;
            if (_windowImeCache.Count > 32)
            {
                List<IntPtr> dead = new List<IntPtr>();
                foreach (IntPtr key in _windowImeCache.Keys)
                {
                    if (!NativeMethods.IsWindow(key)) dead.Add(key);
                }
                foreach (IntPtr key in dead) _windowImeCache.Remove(key);
                if (_windowImeCache.Count > 64) _windowImeCache.Clear();
            }
        }

        private void ApplyPollResult(ImeCheckState bgState, IntPtr fg, bool isExternal, bool needImeCheck, bool oneShot, bool imeDisabled, bool settled)
        {
            if (IsDisposed) return;
            if (needImeCheck && !_onlyWhenWeasel) return;

            ImeCheckState curTsf = needImeCheck ? ImeWatcher.CheckWeaselTsfFallback() : ImeCheckState.Unknown;
            bool tsfChanged = curTsf != ImeCheckState.Unknown
                && _lastGlobalTsfState != ImeCheckState.Unknown
                && curTsf != _lastGlobalTsfState;
            if (curTsf != ImeCheckState.Unknown) _lastGlobalTsfState = curTsf;

            ImeCheckState finalState;
            if (!needImeCheck) finalState = bgState;
            else if (bgState != ImeCheckState.Unknown)
            {
                finalState = bgState;
                _lastDecisiveImeState = bgState;
                if (isExternal && settled) RecordWindowIme(fg, bgState);
            }
            else if (imeDisabled)
            {
                ImeCheckState cached;
                if (tsfChanged)
                {
                    finalState = curTsf;
                    _lastDecisiveImeState = curTsf;
                    if (isExternal) RecordWindowIme(fg, curTsf);
                }
                else if (isExternal && fg != IntPtr.Zero && _windowImeCache.TryGetValue(fg, out cached)) finalState = cached;
                else if (!isExternal && _lastExternalHwnd != IntPtr.Zero && _windowImeCache.TryGetValue(_lastExternalHwnd, out cached)) finalState = cached;
                else if (!isExternal && _lastDecisiveImeState != ImeCheckState.Unknown) finalState = _lastDecisiveImeState;
                else if (curTsf != ImeCheckState.Unknown) finalState = curTsf;
                else finalState = _lastDecisiveImeState != ImeCheckState.Unknown ? _lastDecisiveImeState : ImeCheckState.NotWeasel;
            }
            else finalState = curTsf;

            _latestImeState = finalState;
            if (isExternal)
            {
                _lastExternalHwnd = fg;
                _lastExternalImeState = finalState;
            }
            else if (oneShot && _lastExternalHwnd != IntPtr.Zero)
            {
                _lastExternalImeState = finalState;
            }
            SyncVisibilityWithIme();
        }

        private bool IsManagerForeground()
        {
            if (_managerProc == null) return false;
            try
            {
                if (_managerProc.HasExited) return false;
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == IntPtr.Zero) return false;
                uint pid;
                NativeMethods.GetWindowThreadProcessId(fg, out pid);
                return pid == (uint)_managerProc.Id;
            }
            catch { return false; }
        }

        public void SyncVisibilityWithIme()
        {
            if (IsDisposed || _isDragging) return;
            if (_hideFloatingBar)
            {
                if (_ctxMenu != null && _ctxMenu.Visible) _ctxMenu.Close();
                if (Visible) Hide();
                return;
            }
            if (_ctxMenu != null && _ctxMenu.Visible) return;
            bool shouldShow = !_onlyWhenWeasel || IsManagerForeground() || _latestImeState != ImeCheckState.NotWeasel;
            if (shouldShow && !Visible)
            {
                if (!_positioned) EnsurePositioned();
                Show();
                RenderLayered();
                NativeMethods.EnsureTopmostNoActivate(Handle);
                _lastForegroundHwnd = NativeMethods.GetForegroundWindow();
            }
            else if (!shouldShow && Visible)
            {
                Hide();
            }
            else if (shouldShow && Visible)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg != _lastForegroundHwnd)
                {
                    _lastForegroundHwnd = fg;
                    NativeMethods.ReassertTopmostNoActivate(Handle);
                }
            }
        }

        private static void ClampPixelIntoVirtualScreen(ref int pxX, ref int pxY, int pxW, int pxH)
        {
            Rectangle vs = Forms.SystemInformation.VirtualScreen;
            int maxX = vs.Left + Math.Max(0, vs.Width - pxW);
            int maxY = vs.Top + Math.Max(0, vs.Height - pxH);
            pxX = Math.Max(vs.Left, Math.Min(maxX, pxX));
            pxY = Math.Max(vs.Top, Math.Min(maxY, pxY));
        }

        private void EnsurePositioned()
        {
            int w = Math.Max(1, Width);
            int h = Math.Max(1, Height);
            int pxX, pxY;
            if (LocalPrefs.TryGetPixelPosition(out pxX, out pxY))
            {
                ClampPixelIntoVirtualScreen(ref pxX, ref pxY, w, h);
                Location = new Point(pxX, pxY);
                NativeMethods.MoveWindowPixelPos(Handle, pxX, pxY);
                _positioned = true;
                return;
            }
            double x, y;
            if (LocalPrefs.TryGetPosition(out x, out y))
            {
                pxX = (int)Math.Round(x * _dpiScale);
                pxY = (int)Math.Round(y * _dpiScale);
            }
            else
            {
                Rectangle wa = Forms.Screen.PrimaryScreen.WorkingArea;
                pxX = wa.Right - w - (int)Math.Round(28 * _dpiScale);
                pxY = wa.Bottom - h - (int)Math.Round(20 * _dpiScale);
            }
            ClampPixelIntoVirtualScreen(ref pxX, ref pxY, w, h);
            Location = new Point(pxX, pxY);
            NativeMethods.MoveWindowPixelPos(Handle, pxX, pxY);
            _positioned = true;
        }

        private void SaveCurrentPixelPos()
        {
            NativeMethods.RECT rc;
            if (IsHandleCreated && NativeMethods.GetWindowRect(Handle, out rc))
            {
                int pxX = rc.Left, pxY = rc.Top;
                int pxW = Math.Max(1, rc.Right - rc.Left);
                int pxH = Math.Max(1, rc.Bottom - rc.Top);
                ClampPixelIntoVirtualScreen(ref pxX, ref pxY, pxW, pxH);
                if (pxX != rc.Left || pxY != rc.Top) NativeMethods.MoveWindowPixelPos(Handle, pxX, pxY);
                LocalPrefs.SavePixelPosition(pxX, pxY);
            }
        }

        public void OpenManager()
        {
            // Reuse existing on-demand WPF settings process if already open.
            if (WolfffIpc.Signal(WolfffIpc.FocusManagerEvent)) return;

            try
            {
                string exe = Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(exe)) exe = Process.GetCurrentProcess().MainModule.FileName;
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = exe,
                    Arguments = "--manager-ui",
                    WorkingDirectory = Path.GetDirectoryName(exe),
                    UseShellExecute = false
                };
                Process proc = Process.Start(psi);
                if (proc != null)
                {
                    if (_managerProc != null)
                    {
                        try { _managerProc.Dispose(); } catch { }
                    }
                    _managerProc = proc;
                    try
                    {
                        proc.EnableRaisingEvents = true;
                        proc.Exited += delegate
                        {
                            if (!IsDisposed && IsHandleCreated)
                            {
                                try
                                {
                                    BeginInvoke(new Action(delegate
                                    {
                                        HandleReloadBarSignal();
                                        NativeMethods.TrimProcessMemory();
                                    }));
                                }
                                catch { }
                            }
                        };
                    }
                    catch { }
                }
            }
            catch (Exception ex)
            {
                AppLog.Write("StatusBarWindow.OpenManager", ex);
                ShowTrayBalloon("Wolfff · 设置", "无法打开设置窗口：" + ex.Message, Forms.ToolTipIcon.Error);
            }
        }
    }
}

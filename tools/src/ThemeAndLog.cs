using System;
using System.Globalization;
using System.Collections.Generic;
using System.Windows.Data;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Drawing = System.Drawing;

namespace RimeBar
{
    public static class AppLog
    {
        private const long MaxLogBytes = 1024 * 1024;
        private static readonly object _sync = new object();

        public static void Write(string context, Exception ex)
        {
            try
            {
                lock (_sync)
                {
                    string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rimebar_error.log");
                    if (File.Exists(path) && new FileInfo(path).Length > MaxLogBytes)
                    {
                        string oldPath = path + ".old";
                        if (File.Exists(oldPath)) File.Delete(oldPath);
                        File.Move(path, oldPath);
                    }
                    string entry = string.Format(CultureInfo.InvariantCulture, "[{0:yyyy-MM-dd HH:mm:ss}] {1}: {2}{3}",
                        DateTime.Now, context, ex, Environment.NewLine);
                    File.AppendAllText(path, entry, RimePaths.Utf8NoBom);
                }
            }
            catch { }
        }
    }

    public static class PageUi
    {
        public static readonly DependencyProperty RoleProperty =
            DependencyProperty.RegisterAttached("Role", typeof(string), typeof(PageUi),
                new FrameworkPropertyMetadata("Secondary"));

        public static string GetRole(DependencyObject d) { return (string)d.GetValue(RoleProperty); }
        public static void SetRole(DependencyObject d, string value) { d.SetValue(RoleProperty, value); }

        public static readonly DependencyProperty SelectedProperty =
            DependencyProperty.RegisterAttached("Selected", typeof(bool), typeof(PageUi),
                new FrameworkPropertyMetadata(false));

        public static bool GetSelected(DependencyObject d) { return (bool)d.GetValue(SelectedProperty); }
        public static void SetSelected(DependencyObject d, bool value) { d.SetValue(SelectedProperty, value); }

        public static readonly DependencyProperty FlatCornersProperty =
            DependencyProperty.RegisterAttached("FlatCorners", typeof(bool), typeof(PageUi),
                new FrameworkPropertyMetadata(false));

        public static bool GetFlatCorners(DependencyObject d) { return (bool)d.GetValue(FlatCornersProperty); }
        public static void SetFlatCorners(DependencyObject d, bool value) { d.SetValue(FlatCornersProperty, value); }
    }

    public static partial class Theme
    {
        private static readonly Dictionary<SolidColorBrush, SolidColorBrush> Sources = new Dictionary<SolidColorBrush, SolidColorBrush>();
        private static readonly Dictionary<SolidColorBrush, Color> Defaults = new Dictionary<SolidColorBrush, Color>();
        public static readonly SolidColorBrush BgMain = Token("#F3F5FA");
        public static readonly SolidColorBrush BgCard = Token("#FAFBFD");
        public static readonly SolidColorBrush BgWhite = Token("#FFFFFF");
        public static readonly SolidColorBrush Border = Token("#D3D8E6");
        public static readonly SolidColorBrush Divider = Token("#DCE0EC");
        public static readonly SolidColorBrush TextPrimary = Token("#4C4F69");
        public static readonly SolidColorBrush TextStrong = Token("#2E3148");
        public static readonly SolidColorBrush TextMuted = Token("#686E86");
        public static readonly SolidColorBrush HoverFill = Token("#E2E6F8");
        public static readonly SolidColorBrush ActiveBorder = Token("#B4BEFE");
        public static readonly SolidColorBrush Accent = Token("#5868D6");
        public static readonly SolidColorBrush AccentHover = Token("#4756BC");
        public static readonly SolidColorBrush Danger = Token("#D20F39");
        public static readonly SolidColorBrush DangerBg = Token("#FDE8EC");
        public static readonly SolidColorBrush Success = Token("#40A02B");
        public static readonly SolidColorBrush OnAccent = Token("#FFFFFF");
        public static readonly Color ShadowColor = (Color)ColorConverter.ConvertFromString("#4C4F69");
        public static readonly FontFamily UiFont = new FontFamily("Segoe UI Variable Text, Microsoft YaHei UI, Segoe UI");

        private static readonly Dictionary<string, SolidColorBrush> HexCache =
            new Dictionary<string, SolidColorBrush>(StringComparer.OrdinalIgnoreCase);
        private static bool _appIconLoaded;
        private static ImageSource _appIcon;

        private static IntPtr LoadEmbeddedHicon(int size)
        {
            return NativeMethods.LoadImage(
                NativeMethods.GetModuleHandle(null),
                NativeMethods.IDI_APPLICATION,
                NativeMethods.IMAGE_ICON,
                size,
                size,
                NativeMethods.LR_DEFAULTCOLOR);
        }

        public static ImageSource AppIcon
        {
            get
            {
                if (!_appIconLoaded)
                {
                    _appIconLoaded = true;
                    IntPtr hIcon = IntPtr.Zero;
                    try
                    {
                        hIcon = LoadEmbeddedHicon(32);
                        if (hIcon != IntPtr.Zero)
                        {
                            BitmapSource src = Imaging.CreateBitmapSourceFromHIcon(
                                hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                            src.Freeze();
                            _appIcon = src;
                        }
                    }
                    catch (Exception ex) { AppLog.Write("Theme.AppIcon", ex); }
                    finally
                    {
                        if (hIcon != IntPtr.Zero) NativeMethods.DestroyIcon(hIcon);
                    }
                }
                return _appIcon;
            }
        }

        public static Drawing.Icon CreateTrayIcon(int size, bool traditional, out IntPtr hIcon)
        {
            hIcon = IntPtr.Zero;
            IntPtr loaded = IntPtr.Zero;
            try
            {
                loaded = LoadEmbeddedHicon(size);
                if (loaded == IntPtr.Zero) return null;
                if (!traditional)
                {
                    hIcon = loaded;
                    loaded = IntPtr.Zero;
                    return Drawing.Icon.FromHandle(hIcon);
                }
                using (Drawing.Icon baseIcon = Drawing.Icon.FromHandle(loaded))
                using (Drawing.Bitmap bmp = baseIcon.ToBitmap())
                using (Drawing.Graphics g = Drawing.Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = Drawing.Drawing2D.SmoothingMode.AntiAlias;
                    int d = Math.Max(5, (int)Math.Round(size * 0.28));
                    g.FillEllipse(Drawing.Brushes.White, 1, 1, d, d);
                    using (Drawing.SolidBrush fill = new Drawing.SolidBrush(Drawing.Color.FromArgb(88, 104, 214)))
                    {
                        g.FillEllipse(fill, 2, 2, Math.Max(3, d - 2), Math.Max(3, d - 2));
                    }
                    hIcon = bmp.GetHicon();
                    return Drawing.Icon.FromHandle(hIcon);
                }
            }
            catch (Exception ex)
            {
                if (hIcon != IntPtr.Zero)
                {
                    NativeMethods.DestroyIcon(hIcon);
                    hIcon = IntPtr.Zero;
                }
                AppLog.Write("Theme.CreateTrayIcon", ex);
                return null;
            }
            finally
            {
                if (loaded != IntPtr.Zero) NativeMethods.DestroyIcon(loaded);
            }
        }

        public static void InstallControls(ResourceDictionary resources)
        {
            if (resources.Contains("PageButtonStyle")) return;
            using (var stream = typeof(Theme).Assembly.GetManifestResourceStream("RimeBar.PageControls.xaml"))
                resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Load(stream));
            resources["Paper"] = BgWhite;
            resources["Ink"] = TextPrimary;
            resources["StrongInk"] = TextStrong;
            resources["MutedInk"] = TextMuted;
            resources["Tint"] = HoverFill;
            resources["Edge"] = Border;
            resources["HighlightEdge"] = ActiveBorder;
            resources["Action"] = Accent;
            resources["ActionText"] = OnAccent;
        }

        // Binding keeps WPF styles from freezing the shared color tokens.
        private static SolidColorBrush Token(string hex)
        {
            var source = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            var brush = new SolidColorBrush();
            BindingOperations.SetBinding(brush, SolidColorBrush.ColorProperty,
                new Binding("Color") { Source = source, Mode = BindingMode.OneWay });
            Sources[brush] = source;
            Defaults[brush] = source.Color;
            return brush;
        }

        private static Color Mix(Color a, Color b, double ratio)
        {
            return Color.FromRgb((byte)(a.R + (b.R-a.R)*ratio), (byte)(a.G + (b.G-a.G)*ratio), (byte)(a.B + (b.B-a.B)*ratio));
        }

        private static double Channel(byte value)
        {
            double c = value / 255.0;
            return c <= .04045 ? c / 12.92 : Math.Pow((c + .055) / 1.055, 2.4);
        }

        private static double Light(Color c)
        {
            return .2126 * Channel(c.R) + .7152 * Channel(c.G) + .0722 * Channel(c.B);
        }

        private static Color Ink(Color bg) { return Light(bg) > .179 ? Colors.Black : Colors.White; }

        private static Color Readable(Color fg, Color bg)
        {
            double a = Light(bg) + .05;
            for (int n = 0; n < 24; n++)
            {
                double b = Light(fg) + .05;
                if (Math.Max(a,b) >= 4.5 * Math.Min(a,b)) return fg;
                fg = Mix(fg, Ink(bg), .15);
            }
            return Ink(bg);
        }

        // The floating bar owns separate brushes. Changing a page palette never retints it.
        public static readonly SolidColorBrush BarMain = Token("#F3F5FA");
        public static readonly SolidColorBrush BarPaper = Token("#FFFFFF");
        public static readonly SolidColorBrush BarBorder = Token("#D3D8E6");
        public static readonly SolidColorBrush BarDivider = Token("#DCE0EC");
        public static readonly SolidColorBrush BarText = Token("#4C4F69");
        public static readonly SolidColorBrush BarAccent = Token("#5868D6");
        public static readonly SolidColorBrush BarHover = Token("#E2E6F8");
        public static readonly SolidColorBrush BarActive = Token("#B4BEFE");
        public static readonly SolidColorBrush BarGrip = Token("#B5BACB");

        private static Color Opaque(Color c) { return Color.FromRgb(c.R, c.G, c.B); }

        internal static void Apply(WeaselSkin skin)
        {
            if (skin == null)
            {
                foreach (var brush in new[] { BarMain, BarPaper, BarBorder, BarDivider, BarText, BarAccent, BarHover, BarActive, BarGrip })
                    Sources[brush].Color = Defaults[brush];
                return;
            }
            Color paper = Opaque(skin.GetColor("back_color", Colors.White));
            Color text = Readable(Opaque(skin.GetColor("candidate_text_color", Ink(paper))), paper);
            Color mark = skin.GetColor("hilited_mark_color", skin.GetColor("hilited_candidate_back_color", Defaults[BarAccent]));
            if (mark.A == 0 || Math.Abs(Light(mark)-Light(paper)) < .025)
                mark = skin.GetColor("hilited_candidate_text_color", Defaults[BarAccent]);
            Color accent = Readable(Opaque(mark), paper);
            Sources[BarMain].Color = paper;
            Sources[BarPaper].Color = paper;
            Sources[BarText].Color = text;
            Sources[BarAccent].Color = accent;
            Sources[BarHover].Color = Mix(paper, accent, .12);
            Sources[BarActive].Color = Mix(paper, accent, .45);
            Sources[BarBorder].Color = Mix(paper, text, .24);
            Sources[BarDivider].Color = Mix(paper, text, .15);
            Sources[BarGrip].Color = Mix(paper, text, .42);
        }

        public static void Refresh()
        {
            WeaselSkin current = null;
            if (LocalPrefs.GetFlag("follow_skin", false))
            {
                try
                {
                    string text = File.ReadAllText(RimePaths.GetWeaselCustomFile(), RimePaths.Utf8NoBom);
                    string light = YamlPatch.ReadString(text, "style/color_scheme");
                    string dark = YamlPatch.ReadString(text, "style/color_scheme_dark");
                    bool useDark = false;
                    if (!string.IsNullOrEmpty(dark))
                    {
                        object regVal = Registry.GetValue(
                            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                            "AppsUseLightTheme", 1);
                        useDark = regVal != null && Convert.ToInt32(regVal) == 0;
                    }
                    string id = useDark ? dark : light;
                    current = SkinStore.FindSkinById(text, id);
                }
                catch (Exception ex) { AppLog.Write("Theme.Refresh", ex); }
            }
            Apply(current);
        }

        public static SolidColorBrush FrozenBrush(Color c)
        {
            SolidColorBrush brush = new SolidColorBrush(c);
            brush.Freeze();
            return brush;
        }

        public static SolidColorBrush BrushFromHex(string hex)
        {
            SolidColorBrush cached;
            if (HexCache.TryGetValue(hex, out cached)) return cached;
            cached = FrozenBrush((Color)ColorConverter.ConvertFromString(hex));
            HexCache[hex] = cached;
            return cached;
        }

        public static DrawingBrush DitherBrush(string hexA, string hexB)
        {
            var a = BrushFromHex(hexA);
            var b = BrushFromHex(hexB);
            var group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(a, null, new RectangleGeometry(new Rect(0, 0, 2, 2))));
            var dots = new GeometryGroup();
            dots.Children.Add(new RectangleGeometry(new Rect(0, 0, 1, 1)));
            dots.Children.Add(new RectangleGeometry(new Rect(1, 1, 1, 1)));
            group.Children.Add(new GeometryDrawing(b, null, dots));
            var brush = new DrawingBrush(group)
            {
                Viewport = new Rect(0, 0, 2, 2),
                ViewportUnits = BrushMappingMode.Absolute,
                TileMode = TileMode.Tile
            };
            brush.Freeze();
            return brush;
        }
    }
}

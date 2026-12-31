using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;

namespace RimeBar
{
    public static partial class Theme
    {
        internal static void SetPagePalette(string name)
        {
            var tokens = new[] { BgMain, BgCard, BgWhite, Border, Divider, TextPrimary, TextStrong, TextMuted,
                HoverFill, ActiveBorder, Accent, AccentHover, Danger, DangerBg, Success, OnAccent };
            string colors =
                name == "win98" ?
                    "C0C0C0 F2F2F2 FFFFFF 808080 9A9A9A 111111 000000 404040 D6E3F7 000080 000080 10499E 970016 F5D6DA 005A24 FFFFFF" :
                name == "choco" ?
                    "EED0AA FBF0DD FFF9EE 684030 CFA382 4F2A1F 331A15 7B4E3A FFE7B3 663322 863D25 682D1A A6222E FFD8CC 24633C FFF6D7" :
                name == "taro" ?
                    "EEE5F5 F7F1FC FFFCFF BDA6D1 DFD2EB 412D54 2E1B42 6E5382 F4E6FA C96828 6B4191 553178 C5314F FDE5EA 2B7A54 FFFDF7" :
                name == "summer_ascii" ?
                    "D9F1EC EFFBF8 FAFFFD 5EA39E B0DDD5 103E45 08292F 3A6C72 D6F3ED D46D26 08646B 064C53 C0382B FFE4DE 187544 FFFDF5" :
                    null;
            string[] values = colors == null ? null : colors.Split(' ');
            for (int i = 0; i < tokens.Length; i++)
                Sources[tokens[i]].Color = values == null ? Defaults[tokens[i]] : (Color)ColorConverter.ConvertFromString("#" + values[i]);
        }
    }

    public partial class ManagerWindow
    {
        private static readonly Brush Win98DitherTab = Theme.DitherBrush("#DFDFDF", "#F7F7F7");
        private static readonly Brush Win98DitherTrack = Theme.DitherBrush("#DFDFDF", "#F2F2F2");

        // Button chrome brush keys mapped in exact order to the per-theme palette rows below.
        // Special tokens: "-" = Transparent, "D" = Win98DitherTab.
        private static readonly string[] ButtonColorKeys =
        {
            "BevelInTL", "BevelInBR", "BtnPriBevelInTL", "BtnPriBevelInBR",
            "BtnSelBevelInTL", "BtnSelBevelInBR", "BevelPressInTL", "BevelPressInBR",
            "BtnPriBg", "BtnPriFg", "BtnPriBorder", "BtnPriHoverBg", "BtnPriHoverBorder", "BtnPriPressBg", "BtnPriShadow",
            "BtnSecBg", "BtnSecFg", "BtnSecBorder", "BtnSecHoverBg", "BtnSecHoverBorder", "BtnSecPressBg", "BtnSecShadow",
            "BtnDngBg", "BtnDngFg", "BtnDngBorder", "BtnDngHoverBg", "BtnDngHoverBorder", "BtnDngPressBg", "BtnDngShadow",
            "BtnNavBg", "BtnNavFg", "BtnNavBorder", "BtnNavHoverBg", "BtnNavHoverBorder", "BtnNavShadow",
            "BtnTabBg", "BtnTabFg", "BtnTabBorder", "BtnTabHoverBg", "BtnTabHoverBorder",
            "BtnSelBg", "BtnSelFg", "BtnSelBorder", "BtnSelShadow",
            "BtnDisBg", "BtnDisFg", "BtnDisBorder"
        };

        private static readonly Dictionary<string, string> ButtonPalettes = new Dictionary<string, string>
        {
            { "win98",
                "#DFDFDF #808080 #E4E4E4 #808080 #808080 #DFDFDF #808080 #DFDFDF " +
                "#C0C0C0 #000080 - #CCD4E4 - #B4B4B4 - " +
                "#C0C0C0 #000000 - #CECECE - #B4B4B4 - " +
                "#C0C0C0 #970016 - #E0C8CC - #C6A8AD - " +
                "#C0C0C0 #000000 - #D0D0D0 - - " +
                "#C0C0C0 #000000 - #CECECE - " +
                "D #000080 - - " +
                "#C0C0C0 #767676 -" },
            { "choco",
                "#FFFFFF #D8AC80 #BC6C44 #522113 #FFF5C4 #D48A30 #40000000 - " +
                "#853B24 #FFF6D7 #3E1B12 #9C482C #3E1B12 #6B2D1A #3E1B12 " +
                "#FFF4DF #4A261C #5C3324 #FFEBC0 #49261F #F2D5A5 #8C593D " +
                "#FFF1EC #A6202C #8C252E #FFD7CE #7A1922 #F2BEB3 #9E4448 " +
                "#FFF4DF #4A261C #30150E #FCE1B5 #30150E #240E08 " +
                "#FFF6E5 #4F2A1F #684030 #FCE3B8 #49261F " +
                "#FFD36E #3B1C12 #49261F #49261F " +
                "#DFC19E #754F3B #A37C60" },
            { "taro",
                "#CCFFFFFF - #44FFFFFF - #CCFFF7E6 - - - " +
                "#6C4294 #FFFBF2 #522E75 #7D4EA8 #DF823B #58337B #3F205D " +
                "#FFF9FF #452D5C #C2A9D8 #F3E7FA #9A74C2 #E9D7F5 #A88BC4 " +
                "#FFF7F9 #C22E4D #DFA2B2 #FDE4EA #C93654 #F7CDD7 #C87E91 " +
                "#FFF8FF #452D5C #B698D1 #F1E2FA #E59F62 #361D4F " +
                "#FFF9FF #452D5C #C6AFDC #F3E7FA #A07AC6 " +
                "#FFE0B5 #442161 #DF7630 #C45D1E " +
                "#DFD2EC #7B6294 #C3B0D8" },
            { "summer_ascii",
                "#CCFFFFFF - #34B0AA - #FFF9DF - - - " +
                "#08646B #FFFDF2 #043940 #0C7B83 #EBB63E #064C53 #043138 " +
                "#F7FFFD #0B3E45 #42918D #D6F3ED #08646B #C0EAE2 #85C5BE " +
                "#FFF9F7 #BA3325 #C4483B #FFE6E0 #A62619 #F7CFC7 #E39E96 " +
                "#F7FFFD #0B3E45 #2B7A78 #D2F2EB #F5BE49 #03282E " +
                "#F7FFFD #0E4047 #58A09B #D6F3ED #08646B " +
                "#FFEBA8 #063B42 #D46D26 #D46D26 " +
                "#C5E5DF #457775 #81B8B2" },
            { "lavender",
                "#AAFFFFFF - #38FFFFFF - #CCFFFFFF - - - " +
                "#5868D6 #FFFFFF #4C5CC7 #4B5BC7 #404FB8 #3F4EB6 #3948AD " +
                "#FFFFFF #444862 #D4D9E8 #F2F4FE #A6B1F0 #E6EAFC #C1C8DC " +
                "#FFFFFF #C9183E #E6C7CE #FDECEF #DE6A82 #FAD6DE #DBB2BC " +
                "#FAFBFD #4A4F6B #E4E8F5 #EEF1FC #C5CCF2 #D8DDF0 " +
                "#FFFFFF #464A63 #D6DBEB #F1F3FD #B4BEFE " +
                "#DFE4FC #3C4CC0 #8E9CEF #697AE3 " +
                "#E9ECF6 #858EB0 #D6DCEB" }
        };

        private ResourceDictionary _themeResources;
        private ScrollViewer _imeSkins;
        private Grid _pageSkins;
        private Button _imeTab, _pageTab;
        private CheckBox _followBar;
        private string _pageName;
        private Viewbox _headerArt;
        private Border _pageHeader, _pageMark, _pageFooter, _pageFooterRim, _statusWell, _statusWellOuter;
        private TextBlock _pageBrand;
        private readonly Dictionary<string, Button> _pageButtons = new Dictionary<string, Button>();

        private void BuildAppearance()
        {
            _tabSkinsPanel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _tabSkinsPanel.RowDefinitions.Add(new RowDefinition());
            DockPanel top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _imeTab = CreateSubTabButton("输入法皮肤", delegate { ShowAppearance(false); });
            _imeTab.FontSize = 15.5;
            _imeTab.Padding = new Thickness(12, 6, 12, 6);
            _imeTab.Margin = new Thickness(0);
            _pageTab = CreateSubTabButton("页面皮肤", delegate { ShowAppearance(true); });
            _pageTab.FontSize = 15.5;
            _pageTab.Padding = new Thickness(12, 6, 12, 6);
            _pageTab.Margin = new Thickness(5, 0, 0, 0);
            top.Children.Add(_imeTab);
            top.Children.Add(_pageTab);
            _followBar = CreateStyledCheckBox("同时应用到状态栏");
            _followBar.HorizontalAlignment = HorizontalAlignment.Right;
            _followBar.Margin = new Thickness(0, 0, 3, 0);
            _followBar.IsChecked = LocalPrefs.GetFlag("follow_skin", false);
            _followBar.Click += delegate
            {
                LocalPrefs.SetFlag("follow_skin", _followBar.IsChecked == true);
                Theme.Refresh();
                WolfffIpc.Signal(WolfffIpc.ReloadBarEvent);
                SetStatus(_followBar.IsChecked == true ? "状态栏将随已启用的输入法皮肤切换" : "状态栏已恢复默认配色", Theme.Success);
            };
            top.Children.Add(_followBar);
            _tabSkinsPanel.Children.Add(top);
            Grid editor = BuildSkinsTab();
            // Preserve comfortable multi-line color/style editing height (including at 1080x650 and high DPI).
            _imeSkins = new ScrollViewer { Content = editor, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
            editor.MinWidth = 1010;
            editor.MinHeight = 580;
            _imeSkins.SizeChanged += delegate
            {
                if (_imeSkins.ActualWidth <= 0 || _imeSkins.ActualHeight <= 0) return;
                bool needV = _imeSkins.ActualHeight < 580;
                double availW = _imeSkins.ActualWidth - (needV ? SystemParameters.VerticalScrollBarWidth : 0);
                bool needH = availW < 1010;
                double availH = _imeSkins.ActualHeight - (needH ? SystemParameters.HorizontalScrollBarHeight : 0);
                if (needH && !needV && availH < 580) needV = true;
                _imeSkins.VerticalScrollBarVisibility = needV ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled;
                _imeSkins.HorizontalScrollBarVisibility = needH ? ScrollBarVisibility.Visible : ScrollBarVisibility.Disabled;
                editor.Width = needH ? 1010 : double.NaN;
                editor.Height = needV ? 580 : double.NaN;
            };
            Grid.SetRow(_imeSkins, 1);
            _tabSkinsPanel.Children.Add(_imeSkins);
            LoadSkinsData();
            ShowAppearance(false);
        }

        private void ShowAppearance(bool page)
        {
            if (page && _pageSkins == null)
            {
                _pageSkins = BuildPageSkins();
                Grid.SetRow(_pageSkins, 1);
                _tabSkinsPanel.Children.Add(_pageSkins);
            }
            StyleNavTab(_imeTab, !page);
            StyleNavTab(_pageTab, page);
            _imeSkins.Visibility = _followBar.Visibility = page ? Visibility.Collapsed : Visibility.Visible;
            if (_pageSkins != null) _pageSkins.Visibility = page ? Visibility.Visible : Visibility.Collapsed;
        }

        private static Brush Hex(string hex) { return Theme.BrushFromHex(hex); }

        private static Brush ResolveBrushToken(string token)
        {
            if (token == "-") return Brushes.Transparent;
            if (token == "D") return Win98DitherTab;
            return Hex(token);
        }

        private static TranslateTransform Shift(double x, double y)
        {
            var t = new TranslateTransform(x, y);
            t.Freeze();
            return t;
        }

        private static void ApplyThemeResources(ResourceDictionary res, string name)
        {
            bool win = name == "win98", choco = name == "choco", soft = name == "lavender",
                taro = name == "taro", ascii = name == "summer_ascii";
            Brush none = Brushes.Transparent;
            Thickness t0 = new Thickness(0);
            Thickness tl1 = new Thickness(1, 1, 0, 0), br1 = new Thickness(0, 0, 1, 1);
            Thickness tl2 = new Thickness(2, 2, 0, 0), br2 = new Thickness(0, 0, 2, 2);
            Thickness edgeThick = win ? t0 : choco ? new Thickness(2) : taro ? new Thickness(1.5) : new Thickness(1);
            Thickness insetThick = win || choco ? new Thickness(2) : taro ? new Thickness(1.5) : new Thickness(1);

            // Geometry & tactile press motion
            double btnRad = taro ? 14 : soft ? 8 : 0;
            double fldRad = taro ? 9 : soft ? 6 : 0;
            res["Win98BevelVis"] = win ? Visibility.Visible : Visibility.Collapsed;
            res["PageButtonRadius"] = new CornerRadius(btnRad);
            res["FieldRadius"] = new CornerRadius(fldRad);
            res["WellRadius"] = new CornerRadius(taro || soft ? 6 : 0);
            res["PageCardRadius"] = new CornerRadius(taro ? 14 : soft ? 12 : 0);
            res["StepLeft"] = new CornerRadius(fldRad, 0, 0, fldRad);
            res["StepRight"] = new CornerRadius(0, fldRad, fldRad, 0);

            res["BtnShadowVis"] = win ? Visibility.Collapsed : Visibility.Visible;
            res["BtnShadowMargin"] = win ? t0 : choco || ascii ? new Thickness(2, 2, 0, 0) :
                taro ? new Thickness(0.5, 2.5, 0.5, 0) : new Thickness(0.5, 1.5, 0.5, 0);
            res["BtnBodyMargin"] = win ? t0 : choco || ascii ? new Thickness(0, 0, 2, 2) :
                taro ? new Thickness(0, 0, 0, 2.5) : new Thickness(0, 0, 0, 1.5);

            res["BtnBorderEdge"] = res["BtnNavEdge"] = res["BtnSelEdge"] = edgeThick;
            res["BtnContentInset"] = insetThick;

            res["BtnPriOuterThick"] = win ? new Thickness(1) : t0;
            res["BtnPriOuterRing"] = win ? Brushes.Black : none;
            res["PressOffset"] = win ? Shift(0, 0) : choco || ascii ? Shift(2, 2) : taro ? Shift(0, 2) : Shift(0, 1);
            res["LabelPressOffset"] = res["BtnSelOffset"] = win ? Shift(1, 1) : Shift(0, 0);

            res["BevelInTLThick"] = win ? tl1 : choco ? tl2 : taro ? new Thickness(0, 1.5, 0, 0) : new Thickness(0, 1, 0, 0);
            res["BevelInBRThick"] = win ? br1 : choco ? br2 : t0;
            res["BevelInMargin"] = win ? new Thickness(1) : choco ? new Thickness(2) :
                taro ? new Thickness(4, 1.5, 4, 0) : ascii ? new Thickness(1) : new Thickness(1, 1, 1, 0);

            string[] btnColors = ButtonPalettes[ButtonPalettes.ContainsKey(name) ? name : "lavender"].Split(' ');
            for (int i = 0; i < ButtonColorKeys.Length; i++)
                res[ButtonColorKeys[i]] = ResolveBrushToken(btnColors[i]);

            // Card container chrome
            res["CardBg"] = win ? Hex("#D8D8D8") : choco ? Hex("#FFF5E2") :
                taro ? Hex("#FFFBFF") : ascii ? Hex("#F8FFFD") : Brushes.White;
            res["CardBorder"] = win ? none : choco ? Hex("#5C3324") :
                taro ? Hex("#C9B2DE") : ascii ? Hex("#569E99") : Hex("#DDE2F0");
            res["CardBorderThick"] = edgeThick;
            res["CardContentInset"] = insetThick;
            res["CardShadowVis"] = win ? Visibility.Collapsed : Visibility.Visible;
            res["CardShadowBg"] = win ? none : choco ? Hex("#683E2D") :
                taro ? Hex("#D5C0E8") : ascii ? Hex("#8AC9C2") : Hex("#E5E9F4");
            res["CardShadowMargin"] = win ? t0 : choco ? new Thickness(3, 3, 0, 0) :
                taro ? new Thickness(0.5, 2.5, 0.5, 0) : ascii ? new Thickness(2, 2, 0, 0) : new Thickness(0.5, 1.5, 0.5, 0);
            res["CardBodyMargin"] = win ? t0 : choco ? new Thickness(0, 0, 3, 3) :
                taro ? new Thickness(0, 0, 0, 2.5) : ascii ? new Thickness(0, 0, 2, 2) : new Thickness(0, 0, 0, 1.5);

            // Sunken fields (TextBox, ComboBox, DataGrid well)
            res["FieldBorderThick"] = edgeThick;
            res["FlatFieldBorderThick"] = win ? t0 : choco ? new Thickness(0, 2, 0, 2) :
                taro ? new Thickness(0, 1.5, 0, 1.5) : new Thickness(0, 1, 0, 1);
            res["FieldContentInset"] = insetThick;

            // ComboBox dropdown arrow button
            res["PickerArrow"] = ascii ? "[v]" : win || choco ? "▼" : "▾";
            res["PickerArrowSize"] = (soft || taro) ? 14.0 : 10.5;
            res["PickerBtnBg"] = win ? Hex("#C0C0C0") : choco ? Hex("#FFE4A8") : ascii ? Hex("#E3F7F3") : none;
            res["PickerBtnFg"] = win ? Brushes.Black : choco ? Hex("#4A261C") :
                taro ? Hex("#DF7630") : ascii ? Hex("#08646B") : Hex("#5868D6");
            res["PickerBtnWidth"] = win ? 20.0 : 22.0;
            res["PickerBtnDivider"] = choco ? Hex("#5C3324") : ascii ? Hex("#8CC8C2") : none;
            res["PickerBtnDividerThick"] = choco ? new Thickness(2, 0, 0, 0) : ascii ? new Thickness(1, 0, 0, 0) : t0;

            // CheckBox / Switch
            res["SwitchWidth"] = win ? 20.0 : ascii ? 22.0 : choco ? 42.0 : 40.0;
            res["SwitchHeight"] = win ? 20.0 : 22.0;
            res["SwitchRadius"] = new CornerRadius((soft || taro) ? 11 : 0);
            res["SwitchFrame"] = soft ? t0 : edgeThick;
            res["SwitchSurface"] = win ? Brushes.White : choco ? Hex("#DFC09C") :
                taro ? Hex("#E5D7F2") : ascii ? Hex("#FAFFFD") : Hex("#CFD5E8");
            res["SwitchBorder"] = win || soft ? none : choco ? Hex("#5C3324") :
                taro ? Hex("#B99DD4") : Hex("#08646B");
            res["SwitchCheckedBg"] = win ? Brushes.White : choco ? Hex("#853B24") :
                taro ? Hex("#6C4294") : ascii ? Hex("#08646B") : Hex("#5868D6");
            res["SwitchCheckedBorder"] = win || soft ? none : choco ? Hex("#3E1B12") :
                taro ? Hex("#522E75") : Hex("#043940");
            res["SwitchKnobMargin"] = choco ? new Thickness(4) : taro ? new Thickness(3.5) : new Thickness(3);
            res["SwitchKnobBg"] = choco ? Hex("#FFF6DF") : taro ? Hex("#FFF8EC") : Brushes.White;
            res["SwitchKnobOnBg"] = choco ? Hex("#FFD36E") : taro ? Hex("#FFF8EC") : Brushes.White;
            res["SwitchKnobBorder"] = choco ? Hex("#5C3324") : none;
            res["SwitchKnobEdge"] = choco ? new Thickness(1) : t0;
            res["KnobVisibility"] = (win || ascii) ? Visibility.Collapsed : Visibility.Visible;
            res["CheckVisibility"] = (win || ascii) ? Visibility.Visible : Visibility.Collapsed;
            res["SwitchTickFg"] = win ? Brushes.Black : Hex("#FFE899");

            // ScrollBar
            res["ScrollTrackBg"] = win ? Win98DitherTrack : choco ? Hex("#F4DEC0") :
                taro ? Hex("#F6EFFC") : ascii ? Hex("#E6F7F3") : Hex("#F6F8FC");
            res["ScrollStepBg"] = win ? Hex("#C0C0C0") : choco ? Hex("#FFE6B3") : none;
            res["ScrollStepFg"] = win ? Brushes.Black : choco ? Hex("#4A261C") : Theme.TextPrimary;
            res["ScrollStepHoverBg"] = win ? Hex("#D0D0D0") : Theme.HoverFill;
            res["ScrollThumbBg"] = win ? Hex("#C0C0C0") : choco ? Hex("#9C5234") :
                taro ? Hex("#956EC0") : ascii ? Hex("#2A8E8A") : Hex("#8C97E2");
            res["ScrollThumbHoverBg"] = win ? Hex("#CECECE") : choco ? Hex("#853B24") :
                taro ? Hex("#6C4294") : ascii ? Hex("#08646B") : Hex("#5868D6");
            res["ScrollThumbDragBg"] = win ? Hex("#B4B4B4") : Theme.Accent;
            res["ScrollThumbMargin"] = win ? t0 : choco ? new Thickness(1) : ascii ? new Thickness(2) : new Thickness(3);
            res["ScrollThumbRadius"] = new CornerRadius(taro ? 6 : soft ? 5 : 0);

            // DataGrid column header
            res["GridHeaderBg"] = win ? Hex("#C0C0C0") : choco ? Hex("#F2D9B8") :
                taro ? Hex("#F2E8FA") : ascii ? Hex("#E2F5F1") : Hex("#F2F4FA");
            res["GridHeaderFg"] = win ? Brushes.Black : Theme.TextMuted;
            res["GridHeaderBorder"] = win ? Hex("#808080") : Theme.Divider;
            res["GridHeaderEdge"] = win ? new Thickness(0, 0, 1, 1) : new Thickness(0, 0, 0, 1);
        }

        private void SetPageTheme(string name, bool persist)
        {
            if (name != "choco" && name != "lavender" && name != "taro" && name != "summer_ascii") name = "win98";
            _pageName = name;
            bool classic = name == "win98", soft = name == "lavender", taro = name == "taro";
            Theme.SetPagePalette(name);
            FontFamily = (soft || taro) ? Theme.UiFont : new FontFamily(classic ?
                "Tahoma, Microsoft YaHei UI" : "Consolas, Microsoft YaHei UI");
            if (_themeResources == null)
            {
                _themeResources = new ResourceDictionary();
                Theme.InstallControls(_themeResources);
                Resources.MergedDictionaries.Add(_themeResources);
            }
            ApplyThemeResources(_themeResources, name);
            StylePageHeader();
            foreach (var pair in _pageButtons)
            {
                bool on = pair.Key == name;
                pair.Value.Content = on ? "✓  当前使用" : "使用此皮肤";
                pair.Value.IsEnabled = !on;
            }
            if (persist)
            {
                LocalPrefs.SavePageTheme(name);
                SetStatus("页面皮肤已在本机生效，无需重新部署", Theme.Success);
            }
        }

        private void StylePageHeader()
        {
            if (_pageHeader == null) return;
            bool classic = _pageName == "win98", soft = _pageName == "lavender",
                taro = _pageName == "taro", ascii = _pageName == "summer_ascii";
            Brush headerBg;
            if (soft) headerBg = HeaderWash("#EEF0FF", "#FFFFFF");
            else if (classic)
            {
                var grad = new LinearGradientBrush(Color.FromRgb(0, 0, 128), Color.FromRgb(16, 132, 208), 0);
                grad.Freeze();
                headerBg = grad;
            }
            else if (taro) headerBg = HeaderWash("#45275F", "#754D91");
            else if (ascii) headerBg = HeaderWash("#073E49", "#09686B");
            else headerBg = Theme.BrushFromHex("#49261F");

            _headerArt.Child = HeaderScene(_pageName);
            _pageHeader.Background = headerBg;
            _pageHeader.BorderBrush = soft ? Theme.Divider : classic ? Hex("#808080") :
                taro ? Theme.BrushFromHex("#F28C38") : ascii ? Theme.BrushFromHex("#F5BE49") : Theme.BrushFromHex("#D58045");
            _pageHeader.BorderThickness = soft ? new Thickness(0, 0, 0, 1) : classic ? new Thickness(0, 0, 0, 2) :
                taro ? new Thickness(0, 0, 0, 3) : ascii ? new Thickness(0, 0, 0, 2) : new Thickness(0, 0, 0, 4);
            _pageHeader.Padding = soft ? new Thickness(18, 12, 18, 12) : taro ? new Thickness(16, 10, 16, 10) : new Thickness(14, 8, 14, 8);
            _pageBrand.Foreground = soft ? Theme.TextStrong : classic ? Brushes.White :
                taro ? Theme.BrushFromHex("#FFF3D6") : ascii ? Theme.BrushFromHex("#E8FFF9") : Theme.BrushFromHex("#FFDB89");
            _pageBrand.Text = soft ? "Wolfff" : classic ? "Wolfff  -  设置" :
                taro ? "Wolfff  ·  芋泥万圣" : ascii ? "Wolfff / summer.asc" : "Wolfff   8-BIT";
            _pageBrand.FontWeight = FontWeights.Bold;
            _pageMark.CornerRadius = new CornerRadius(soft ? 2 : 0);
            _pageMark.BorderThickness = new Thickness(0);
            _pageMark.BorderBrush = Brushes.Transparent;
            if (soft)
            {
                _pageMark.Width = 4;
                _pageMark.Height = 18;
                _pageMark.Background = Theme.Accent;
                _pageMark.Child = null;
            }
            else if (taro)
            {
                _pageMark.Width = 28;
                _pageMark.Height = 26;
                _pageMark.Background = Brushes.Transparent;
                _pageMark.Child = TaroBadge();
            }
            else if (ascii)
            {
                _pageMark.Width = 34;
                _pageMark.Height = 22;
                _pageMark.Background = Theme.BrushFromHex("#083A40");
                _pageMark.BorderThickness = new Thickness(1);
                _pageMark.BorderBrush = Theme.BrushFromHex("#5FD3CA");
                _pageMark.Child = new TextBlock
                {
                    Text = ">_",
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.BrushFromHex("#FFD966"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                _pageMark.Width = 28;
                _pageMark.Height = 24;
                _pageMark.Background = Brushes.Transparent;
                _pageMark.Child = PixelBadge(classic);
            }

            if (_pageFooter != null)
            {
                _pageFooter.Background = classic ? Hex("#C0C0C0") : soft ? Brushes.White :
                    taro ? Hex("#FAF5FE") : ascii ? Hex("#ECFBF7") : Hex("#F7E3C6");
                _pageFooter.BorderBrush = classic ? Hex("#808080") : soft ? Theme.Divider :
                    taro ? Hex("#D7C3E8") : ascii ? Hex("#569E99") : Hex("#5C3324");
                _pageFooter.BorderThickness = classic || soft ? new Thickness(0, 1, 0, 0) : new Thickness(0, 2, 0, 0);
            }
            if (_pageFooterRim != null)
            {
                _pageFooterRim.BorderBrush = classic ? Brushes.White : Brushes.Transparent;
                _pageFooterRim.BorderThickness = classic ? new Thickness(0, 1, 0, 0) : new Thickness(0);
            }
            if (_statusWell != null && _statusWellOuter != null)
            {
                if (classic)
                {
                    _statusWellOuter.BorderBrush = Brushes.White;
                    _statusWellOuter.BorderThickness = new Thickness(0, 0, 1, 1);
                    _statusWell.Background = Hex("#C0C0C0");
                    _statusWell.BorderBrush = Hex("#808080");
                    _statusWell.BorderThickness = new Thickness(1, 1, 0, 0);
                    _statusWell.Padding = new Thickness(8, 3, 8, 3);
                }
                else
                {
                    _statusWellOuter.BorderBrush = Brushes.Transparent;
                    _statusWellOuter.BorderThickness = new Thickness(0);
                    _statusWell.Background = Brushes.Transparent;
                    _statusWell.BorderBrush = Brushes.Transparent;
                    _statusWell.BorderThickness = new Thickness(0);
                    _statusWell.Padding = new Thickness(0);
                }
            }
        }

        // Cute flat vector ghost wearing a tiny pumpkin witch hat (28 x 26).
        private static UIElement TaroBadge()
        {
            var canvas = new Canvas { Width = 28, Height = 26, SnapsToDevicePixels = true };
            Brush outline = Theme.BrushFromHex("#362054");
            // Ghost body
            var body = new Path
            {
                Data = Geometry.Parse("M 6,23 L 6,15 C 6,10 10,8 14,8 C 18,8 22,10 22,15 L 22,23 Q 19.5,20.8 17.5,23 Q 15.5,20.8 14,23 Q 12.5,20.8 10.5,23 Q 8.5,20.8 6,23 Z"),
                Fill = Theme.BrushFromHex("#FFF9FF"),
                Stroke = outline,
                StrokeThickness = 1.4,
                StrokeLineJoin = PenLineJoin.Round
            };
            canvas.Children.Add(body);
            // Tiny flat pumpkin-orange witch hat
            var hatTop = new Path
            {
                Data = Geometry.Parse("M 8.5,9.5 L 14,1.5 L 19.5,9.5 Z"),
                Fill = Theme.BrushFromHex("#F48A3B"),
                Stroke = outline,
                StrokeThickness = 1.3,
                StrokeLineJoin = PenLineJoin.Round
            };
            var hatBrim = new Path
            {
                Data = Geometry.Parse("M 5.5,10 Q 14,8.2 22.5,10 Q 14,11.6 5.5,10 Z"),
                Fill = Theme.BrushFromHex("#E67527"),
                Stroke = outline,
                StrokeThickness = 1.2
            };
            var hatBand = new Rectangle { Width = 7.5, Height = 2, Fill = Theme.BrushFromHex("#FFE07D") };
            Canvas.SetLeft(hatBand, 10.25); Canvas.SetTop(hatBand, 7.2);
            canvas.Children.Add(hatTop);
            canvas.Children.Add(hatBand);
            canvas.Children.Add(hatBrim);
            // Cute eyes & rosy taro-peach cheeks
            var eyeL = new Ellipse { Width = 2.4, Height = 2.6, Fill = outline };
            var eyeR = new Ellipse { Width = 2.4, Height = 2.6, Fill = outline };
            Canvas.SetLeft(eyeL, 10.2); Canvas.SetTop(eyeL, 14.2);
            Canvas.SetLeft(eyeR, 15.4); Canvas.SetTop(eyeR, 14.2);
            var cheekL = new Ellipse { Width = 3.0, Height = 1.8, Fill = Theme.BrushFromHex("#FFAE85") };
            var cheekR = new Ellipse { Width = 3.0, Height = 1.8, Fill = Theme.BrushFromHex("#FFAE85") };
            Canvas.SetLeft(cheekL, 7.8); Canvas.SetTop(cheekL, 16.8);
            Canvas.SetLeft(cheekR, 17.2); Canvas.SetTop(cheekR, 16.8);
            var smile = new Path
            {
                Data = Geometry.Parse("M 12.6,17.2 Q 14,18.7 15.4,17.2"),
                Stroke = outline,
                StrokeThickness = 1.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            canvas.Children.Add(cheekL);
            canvas.Children.Add(cheekR);
            canvas.Children.Add(eyeL);
            canvas.Children.Add(eyeR);
            canvas.Children.Add(smile);
            return canvas;
        }

        // Original 14 x 12 pixel desktop and controller glyphs. Render at integer scale.
        private static UIElement PixelBadge(bool classic)
        {
            string[] bits = classic ? new[] {
                ".11111111111..", ".122222222213.", ".124444444213.", ".124554444213.",
                ".124544444213.", ".124444444213.", ".122222226213.", ".133333333313.",
                ".....12213....", "..1111111111..", ".122222222213.", ".333333333333."
            } : new[] {
                "....111111....", "...12222221...", "..1111111111..", ".122222222221.",
                ".123222222221.", "12232222255221", "12333222455221", "12232224422221",
                "12222222222221", "12221111112221", ".121......121.", "..1........1.."
            };
            string[] palette = classic ? new[] { "", "F8FFFF", "C5C6C2", "35354A", "018384", "B4FDF3", "82E935" }
                : new[] { "", "FFDF91", "BA6D41", "41201D", "FFE2A3", "FB8F81" };
            var canvas = new Canvas { Width = 28, Height = 24, SnapsToDevicePixels = true };
            for (int n = 1; n < palette.Length; n++)
            {
                var path = new GeometryGroup();
                for (int y = 0; y < bits.Length; y++)
                    for (int x = 0; x < bits[y].Length; x++)
                        if (bits[y][x] == '0' + n) path.Children.Add(new RectangleGeometry(new Rect(2*x, 2*y, 2, 2)));
                path.Freeze();
                canvas.Children.Add(new Path { Data = path, Fill = Theme.BrushFromHex("#" + palette[n]) });
            }
            return canvas;
        }

        private Grid BuildPageSkins()
        {
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            grid.Children.Add(new TextBlock { Text = "页面皮肤即时生效。预览同款输入法后，可在输入法皮肤页单独启用。",
                Margin = new Thickness(6, 2, 0, 8), FontSize = 15, Foreground = Theme.TextPrimary });
            var cards = new UniformGrid { Columns = 3, VerticalAlignment = VerticalAlignment.Top };
            AddPageCard(cards, "win98", "Windows 98", "经典蓝色标题栏 · 立体按键");
            AddPageCard(cards, "choco", "像素巧克力", "可可色机身 · 像素游戏机");
            AddPageCard(cards, "lavender", "浅蓝紫", "原版配色 · 圆角控件");
            AddPageCard(cards, "taro", "芋泥万圣节", "奶芋紫 · 月下南瓜灯");
            AddPageCard(cards, "summer_ascii", "夏日 ASCII", "海盐薄荷 · 字符帆影");
            var scroll = new ScrollViewer
            {
                Content = cards,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            Grid.SetRow(scroll, 1);
            grid.Children.Add(scroll);
            return grid;
        }

        private void AddPageCard(UniformGrid row, string name, string title, string subtitle)
        {
            var stack = new StackPanel();
            var card = CreateThemedCard(stack, new Thickness(11), new Thickness(4));
            stack.Children.Add(PageSample(name));
            stack.Children.Add(new TextBlock { Text = title, FontSize = 18.5, FontWeight = FontWeights.Bold,
                Foreground = Theme.TextStrong, Margin = new Thickness(0, 10, 0, 3) });
            stack.Children.Add(new TextBlock { Text = subtitle, FontSize = 14.5, Foreground = Theme.TextMuted, Margin = new Thickness(0, 0, 0, 10) });
            var button = CreatePrimaryButton(name == _pageName ? "✓  当前使用" : "使用此皮肤", delegate { SetPageTheme(name, true); });
            button.IsEnabled = name != _pageName;
            _pageButtons.Add(name, button);
            var actions = new UniformGrid { Rows = 1, Columns = 2 };
            var preview = CreateSecondaryButton("预览输入法", delegate { PreviewMatchingSkin(name); });
            button.Padding = preview.Padding = new Thickness(4, 6, 4, 6);
            button.Margin = new Thickness(0, 0, 4, 0);
            preview.Margin = new Thickness(4, 0, 0, 0);
            actions.Children.Add(button);
            actions.Children.Add(preview);
            stack.Children.Add(actions);
            row.Children.Add(card);
        }

        private void PreviewMatchingSkin(string name)
        {
            foreach (var skin in _skins)
            {
                if (skin.Id != "wolfff_" + name) continue;
                ShowAppearance(false);
                if (_skinEditorDirty || _isNewSkinDraft)
                {
                    SetStatus("请先保存或取消当前皮肤编辑，再预览同款。", Theme.TextMuted);
                    return;
                }
                _skinFilterGroup = "ALL";
                ClearSkinSearchSilent();
                RefreshSkinList(skin, true);
                return;
            }
            SetStatus("当前小狼毫配置中没有对应皮肤 wolfff_" + name, Theme.Danger);
        }

        private static UIElement PageSample(string name)
        {
            if (name == "taro")
            {
                var bg = Theme.BrushFromHex("#DFCCF5");
                var sample = new Border { Height = 114, Background = bg, CornerRadius = new CornerRadius(10) };
                var shell = new Border
                {
                    Width = 182,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = Theme.BrushFromHex("#FCF9FF"),
                    BorderBrush = Theme.BrushFromHex("#5B388F"),
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(10)
                };
                var box = new StackPanel();
                var header = new Border
                {
                    Background = HeaderWash("#45275F", "#754D91"),
                    CornerRadius = new CornerRadius(8, 8, 0, 0),
                    BorderBrush = Theme.BrushFromHex("#F28C38"),
                    BorderThickness = new Thickness(0, 0, 0, 2),
                    Padding = new Thickness(6, 3, 8, 3)
                };
                var headRow = new DockPanel();
                var icon = TaroBadge();
                headRow.Children.Add(icon);
                headRow.Children.Add(new TextBlock
                {
                    Text = " Wolfff",
                    FontSize = 12,
                    FontWeight = FontWeights.Bold,
                    Foreground = Theme.BrushFromHex("#FFF3D6"),
                    VerticalAlignment = VerticalAlignment.Center
                });
                headRow.Children.Add(new Viewbox { Child = HeaderScene(name), Height = 20 });
                header.Child = headRow;
                box.Children.Add(header);

                var pills = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 7, 8, 6) };
                pills.Children.Add(new Border
                {
                    Background = Theme.BrushFromHex("#FFE0B5"),
                    BorderBrush = Theme.BrushFromHex("#DF7630"),
                    BorderThickness = new Thickness(1, 1, 1, 2.5),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(0, 0, 6, 0),
                    Child = new TextBlock { Text = "南瓜", FontSize = 10.5, Foreground = Theme.BrushFromHex("#442161") }
                });
                pills.Children.Add(new Border
                {
                    Background = Theme.BrushFromHex("#FFF9FF"),
                    BorderBrush = Theme.BrushFromHex("#C2A9D8"),
                    BorderThickness = new Thickness(1, 1, 1, 2.5),
                    CornerRadius = new CornerRadius(9),
                    Padding = new Thickness(7, 2, 7, 2),
                    Child = new TextBlock { Text = "糖果", FontSize = 10.5, Foreground = Theme.BrushFromHex("#452D5C") }
                });
                box.Children.Add(pills);

                box.Children.Add(new Border
                {
                    Width = 66,
                    Padding = new Thickness(6, 3, 6, 3),
                    Margin = new Thickness(0, 0, 8, 6),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Background = Theme.BrushFromHex("#6C4294"),
                    BorderBrush = Theme.BrushFromHex("#3F205D"),
                    BorderThickness = new Thickness(1, 1, 1, 2.5),
                    CornerRadius = new CornerRadius(9),
                    Child = new TextBlock { Text = "Boo! ✦", FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Theme.BrushFromHex("#FFFBF2"), HorizontalAlignment = HorizontalAlignment.Center }
                });
                shell.Child = box;
                sample.Child = shell;
                return sample;
            }

            if (name == "summer_ascii")
            {
                var sample = new Border { Height = 114, Background = Theme.BrushFromHex("#BCECE4") };
                var term = new Border
                {
                    Width = 186,
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = Theme.BrushFromHex("#0B3F47"),
                    BorderBrush = Theme.BrushFromHex("#0B7278"),
                    BorderThickness = new Thickness(2),
                    Padding = new Thickness(8, 6, 8, 6)
                };
                var lines = new StackPanel();
                var mono = new FontFamily("Consolas");
                Action<string, string> line = delegate(string text, string hex)
                {
                    lines.Children.Add(new TextBlock
                    {
                        Text = text,
                        FontFamily = mono,
                        FontSize = 10.5,
                        FontWeight = FontWeights.Bold,
                        Foreground = Theme.BrushFromHex(hex),
                        LineHeight = 14
                    });
                };
                line("> Wolfff / summer.asc", "#FFDA78");
                lines.Children.Add(new Viewbox { Height = 34, Margin = new Thickness(0, 5, 0, 5),
                    Child = HeaderScene(name) });
                line(" [x] 海风    [ ] 阵雨", "#9AF0DE");
                term.Child = lines;
                sample.Child = term;
                return sample;
            }

            bool win = name == "win98", soft = name == "lavender";
            var stdBg = Theme.BrushFromHex(win ? "#008080" : soft ? "#E0E5F7" : "#7A4131");
            var stdSample = new Border { Height = 114, Background = stdBg, CornerRadius = new CornerRadius(soft ? 8 : 0) };
            var face = Theme.BrushFromHex(win ? "#C0C0C0" : soft ? "#FFFFFF" : "#F4B576");
            var ink = Theme.BrushFromHex(win ? "#000080" : soft ? "#5868D6" : "#49261F");
            var screen = new StackPanel();
            var stdShell = new Border { Background = face, BorderBrush = win ? Brushes.White : ink, BorderThickness = new Thickness(soft ? 0 : 2),
                Width = 176, VerticalAlignment = VerticalAlignment.Center, CornerRadius = new CornerRadius(soft ? 9 : 0), Padding = new Thickness(win ? 3 : 9), Child = screen };
            var caption = new DockPanel { Background = soft ? Brushes.Transparent : ink };
            if (!soft) caption.Children.Add(PixelBadge(win));
            caption.Children.Add(new TextBlock { Text = soft ? "●  Wolfff" : win ? " Wolfff           ×" : "  Wolfff • 08",
                FontFamily = new FontFamily("Consolas"), FontSize = 12, FontWeight = FontWeights.Bold, Foreground = soft ? ink : Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            screen.Children.Add(caption);
            if (!soft && !win)
            {
                screen.Children.Add(new TextBlock { Background = Theme.BrushFromHex("#CCE29D"), Foreground = ink, Text = "  ♥ ♥ ♥     01800 ",
                    FontFamily = new FontFamily("Consolas"), FontSize = 11.5, FontWeight = FontWeights.Bold, Padding = new Thickness(5, 4, 5, 4), Margin = new Thickness(0, 4, 0, 4) });
                screen.Children.Add(new TextBlock { Text = " ✚                ● ●", FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = ink, FontFamily = new FontFamily("Consolas") });
            }
            else if (win)
            {
                screen.Children.Add(new TextBlock { Text = "输入配置       外观皮肤", Foreground = Brushes.Black, FontSize = 11, Margin = new Thickness(6, 9, 0, 5) });
                var btnGrid = new Grid { Width = 68, HorizontalAlignment = HorizontalAlignment.Right, SnapsToDevicePixels = true };
                btnGrid.Children.Add(new Border { Background = face, BorderBrush = Brushes.Black, BorderThickness = new Thickness(1) });
                btnGrid.Children.Add(new Border { BorderBrush = Brushes.White, BorderThickness = new Thickness(1, 1, 0, 0), Margin = new Thickness(1) });
                btnGrid.Children.Add(new Border { BorderBrush = Hex("#808080"), BorderThickness = new Thickness(0, 0, 1, 1), Margin = new Thickness(1) });
                btnGrid.Children.Add(new TextBlock { Text = "确 定", FontSize = 11, FontWeight = FontWeights.Bold, Foreground = ink,
                    HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(5, 3, 5, 3) });
                screen.Children.Add(btnGrid);
            }
            else
            {
                screen.Children.Add(new TextBlock { Text = "输入配置       外观皮肤", Foreground = Brushes.Black, FontSize = 11, Margin = new Thickness(6, 9, 0, 5) });
                screen.Children.Add(new Border { Width = 68, Padding = new Thickness(5, 3, 5, 3), HorizontalAlignment = HorizontalAlignment.Right,
                    BorderBrush = Hex("#3948AD"), BorderThickness = new Thickness(1, 1, 1, 2), Background = ink,
                    CornerRadius = new CornerRadius(6), Child = new TextBlock { Text = "确 定", FontSize = 11, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center } });
            }
            stdSample.Child = stdShell;
            return stdSample;
        }
    }
}

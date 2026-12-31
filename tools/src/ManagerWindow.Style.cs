using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RimeBar
{
    public partial class ManagerWindow
    {
        private static readonly FontPresetItem CustomFontSentinel = new FontPresetItem
        {
            DisplayName = "自定义字体（手动输入）",
            MainFontFace = null,
            SecondaryFontFace = null
        };

        private WeaselStyleSettings _styleSettings = new WeaselStyleSettings();
        private bool _suppressStyleEvents;

        // Cached preview FontFamily objects to avoid re-allocating on every keystroke
        private string _cachedMainFontStr;
        private FontFamily _cachedMainFontFamily;
        private string _cachedLblFontStr;
        private FontFamily _cachedLblFontFamily;

        // Typography & layout controls
        private ComboBox _cmbFontPreset;
        private TextBox _txtFontFace;
        private TextBox _txtLabelFontFace;
        private CheckBox _chkHorizontal;
        private CheckBox _chkInlinePreedit;
        private TextBox _txtFontPoint;
        private TextBox _txtLabelFontPoint;
        private TextBox _txtCommentFontPoint;
        private TextBox _txtCandSpacing;
        private TextBox _txtHiliteSpacing;
        private TextBox _txtLineSpacing;
        private TextBox _txtPreeditSpacing;
        private TextBox _txtMarginX;
        private TextBox _txtMarginY;
        private TextBox _txtHilitePadX;
        private TextBox _txtHilitePadY;
        private TextBox _txtCornerRadius;
        private TextBox _txtRoundCorner;
        private TextBox _txtBorderWidth;
        private TextBox _txtShadowRadius;
        private Button _btnApplyStyle;

        private Grid BuildStyleLayoutPanel()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            ScrollViewer sv = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Padding = new Thickness(0, 0, 4, 0)
            };
            StackPanel sp = new StackPanel();

            sp.Children.Add(new TextBlock
            {
                Text = "字体、字号、字距、行距与圆角为全局候选窗样式，对所有浅色与深色皮肤同时生效（修改时上方实时预览）",
                FontSize = 14,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            });

            // Font preset dropdown
            sp.Children.Add(CreateSectionCaption("字体设置"));
            Grid fontPresetRow = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            fontPresetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(108) });
            fontPresetRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock lblPreset = new TextBlock { Text = "常用字体预设", FontSize = 14.5, Foreground = Theme.TextMuted, VerticalAlignment = VerticalAlignment.Center };
            _cmbFontPreset = new ComboBox
            {
                FontSize = 15,
                Padding = new Thickness(8, 4, 8, 4)
            };
            foreach (FontPresetItem preset in WeaselStyleSettings.FontPresets)
            {
                _cmbFontPreset.Items.Add(preset);
            }
            _cmbFontPreset.Items.Add(CustomFontSentinel);
            _cmbFontPreset.SelectionChanged += delegate
            {
                if (_suppressStyleEvents) return;
                FontPresetItem item = _cmbFontPreset.SelectedItem as FontPresetItem;
                if (item == null || item.MainFontFace == null) return;
                _suppressStyleEvents = true;
                _txtFontFace.Text = item.MainFontFace;
                _txtLabelFontFace.Text = item.SecondaryFontFace;
                _suppressStyleEvents = false;
                _styleSettings.FontFace = item.MainFontFace;
                _styleSettings.LabelFontFace = item.SecondaryFontFace;
                _styleSettings.CommentFontFace = item.SecondaryFontFace;
                MarkStyleDirtyAndPreview();
            };
            Grid.SetColumn(lblPreset, 0);
            Grid.SetColumn(_cmbFontPreset, 1);
            fontPresetRow.Children.Add(lblPreset);
            fontPresetRow.Children.Add(_cmbFontPreset);
            sp.Children.Add(fontPresetRow);

            // Main font_face + label/comment font_face
            Grid fontInputs = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            fontInputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fontInputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            fontInputs.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            fontInputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            fontInputs.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddFieldLabel(fontInputs, "候选词主字体 (font_face)", 0);
            AddFieldLabel(fontInputs, "序号 / 注释字体", 2);

            _txtFontFace = CreateStyledTextBox("Segoe UI Variable Text, Microsoft YaHei UI", 0);
            _txtFontFace.FontSize = 14.5;
            _txtFontFace.TextChanged += delegate
            {
                if (_suppressStyleEvents) return;
                string f = (_txtFontFace.Text ?? "").Trim();
                if (string.Equals(f, _styleSettings.FontFace, StringComparison.Ordinal)) return;
                _styleSettings.FontFace = f;
                SyncFontPresetDropdown();
                MarkStyleDirtyAndPreview();
            };
            Grid.SetRow(_txtFontFace, 1); Grid.SetColumn(_txtFontFace, 0);
            fontInputs.Children.Add(_txtFontFace);

            _txtLabelFontFace = CreateStyledTextBox("Segoe UI Variable Text, Microsoft YaHei UI", 0);
            _txtLabelFontFace.FontSize = 14.5;
            _txtLabelFontFace.TextChanged += delegate
            {
                if (_suppressStyleEvents) return;
                string f = (_txtLabelFontFace.Text ?? "").Trim();
                if (string.Equals(f, _styleSettings.LabelFontFace, StringComparison.Ordinal)) return;
                _styleSettings.LabelFontFace = f;
                _styleSettings.CommentFontFace = f;
                SyncFontPresetDropdown();
                MarkStyleDirtyAndPreview();
            };
            Grid.SetRow(_txtLabelFontFace, 1); Grid.SetColumn(_txtLabelFontFace, 2);
            fontInputs.Children.Add(_txtLabelFontFace);
            sp.Children.Add(fontInputs);

            // Font sizes (3 columns)
            Grid sizeRow = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            sizeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            UIElement sMain = BuildStepperField("主字号 (pt)", 8, 36, 1, out _txtFontPoint,
                delegate { return _styleSettings.FontPoint; },
                delegate(int v) { _styleSettings.FontPoint = v; });
            UIElement sLbl = BuildStepperField("序号字号 (pt)", 8, 36, 1, out _txtLabelFontPoint,
                delegate { return _styleSettings.LabelFontPoint; },
                delegate(int v) { _styleSettings.LabelFontPoint = v; });
            UIElement sCmt = BuildStepperField("注释字号 (pt)", 8, 36, 1, out _txtCommentFontPoint,
                delegate { return _styleSettings.CommentFontPoint; },
                delegate(int v) { _styleSettings.CommentFontPoint = v; });
            Grid.SetColumn(sMain, 0);
            Grid.SetColumn(sLbl, 2);
            Grid.SetColumn(sCmt, 4);
            sizeRow.Children.Add(sMain);
            sizeRow.Children.Add(sLbl);
            sizeRow.Children.Add(sCmt);
            sp.Children.Add(sizeRow);

            // Layout direction & inline preedit
            sp.Children.Add(CreateSectionCaption("排版方向、字距与行距"));
            WrapPanel modeChecks = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
            _chkHorizontal = new CheckBox
            {
                Content = "横排候选窗（取消则为竖排）",
                FontSize = 15,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 0, 18, 4)
            };
            _chkHorizontal.Checked += delegate { if (!_suppressStyleEvents && !_styleSettings.Horizontal) { _styleSettings.Horizontal = true; MarkStyleDirtyAndPreview(); } };
            _chkHorizontal.Unchecked += delegate { if (!_suppressStyleEvents && _styleSettings.Horizontal) { _styleSettings.Horizontal = false; MarkStyleDirtyAndPreview(); } };

            _chkInlinePreedit = new CheckBox
            {
                Content = "行内预编辑（取消则在候选窗上方显示拼音）",
                FontSize = 15,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 0, 0, 4)
            };
            _chkInlinePreedit.Checked += delegate { if (!_suppressStyleEvents && !_styleSettings.InlinePreedit) { _styleSettings.InlinePreedit = true; MarkStyleDirtyAndPreview(); } };
            _chkInlinePreedit.Unchecked += delegate { if (!_suppressStyleEvents && _styleSettings.InlinePreedit) { _styleSettings.InlinePreedit = false; MarkStyleDirtyAndPreview(); } };

            modeChecks.Children.Add(_chkHorizontal);
            modeChecks.Children.Add(_chkInlinePreedit);
            sp.Children.Add(modeChecks);

            // Spacing & line spacing (2x2)
            Grid spGrid = CreateTwoColGrid(8);
            AddStepperCell(spGrid, 0, 0, "候选字距 / 词距 (px)", 0, 80, 2, out _txtCandSpacing,
                delegate { return _styleSettings.CandidateSpacing; }, delegate(int v) { _styleSettings.CandidateSpacing = v; });
            AddStepperCell(spGrid, 0, 2, "序号与词间距 (px)", 0, 40, 1, out _txtHiliteSpacing,
                delegate { return _styleSettings.HiliteSpacing; }, delegate(int v) { _styleSettings.HiliteSpacing = v; });
            AddStepperCell(spGrid, 1, 0, "行距增加 (%，0=默认)", 0, 120, 5, out _txtLineSpacing,
                delegate { return _styleSettings.LineSpacing; }, delegate(int v) { _styleSettings.LineSpacing = v; });
            AddStepperCell(spGrid, 1, 2, "编码与候选行距 (px)", 0, 40, 1, out _txtPreeditSpacing,
                delegate { return _styleSettings.Spacing; }, delegate(int v) { _styleSettings.Spacing = v; });
            sp.Children.Add(spGrid);

            // Margins, padding, corners & border (4x2)
            sp.Children.Add(CreateSectionCaption("边距、圆角与边框"));
            Grid boxGrid = CreateTwoColGrid(6);
            AddStepperCell(boxGrid, 0, 0, "窗口左右边距 (margin_x)", 0, 40, 1, out _txtMarginX,
                delegate { return _styleSettings.MarginX; }, delegate(int v) { _styleSettings.MarginX = v; });
            AddStepperCell(boxGrid, 0, 2, "窗口上下边距 (margin_y)", 0, 40, 1, out _txtMarginY,
                delegate { return _styleSettings.MarginY; }, delegate(int v) { _styleSettings.MarginY = v; });
            AddStepperCell(boxGrid, 1, 0, "高亮左右内边距", 0, 32, 1, out _txtHilitePadX,
                delegate { return _styleSettings.HilitePaddingX; }, delegate(int v) { _styleSettings.HilitePaddingX = v; });
            AddStepperCell(boxGrid, 1, 2, "高亮上下内边距", 0, 24, 1, out _txtHilitePadY,
                delegate { return _styleSettings.HilitePaddingY; }, delegate(int v) { _styleSettings.HilitePaddingY = v; });
            AddStepperCell(boxGrid, 2, 0, "窗口圆角 (corner_radius)", 0, 32, 1, out _txtCornerRadius,
                delegate { return _styleSettings.CornerRadius; }, delegate(int v) { _styleSettings.CornerRadius = v; });
            AddStepperCell(boxGrid, 2, 2, "高亮圆角 (round_corner)", 0, 32, 1, out _txtRoundCorner,
                delegate { return _styleSettings.RoundCorner; }, delegate(int v) { _styleSettings.RoundCorner = v; });
            AddStepperCell(boxGrid, 3, 0, "边框宽度 (border_width)", 0, 8, 1, out _txtBorderWidth,
                delegate { return _styleSettings.BorderWidth; }, delegate(int v) { _styleSettings.BorderWidth = v; });
            AddStepperCell(boxGrid, 3, 2, "阴影柔和度 (shadow_radius)", 0, 24, 1, out _txtShadowRadius,
                delegate { return _styleSettings.ShadowRadius; }, delegate(int v) { _styleSettings.ShadowRadius = v; });
            sp.Children.Add(boxGrid);

            sv.Content = sp;
            Grid.SetRow(sv, 0);
            g.Children.Add(sv);

            StackPanel footBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 0, 0)
            };
            Button btnResetStyle = CreateSecondaryButton("恢复默认排版", ResetStyleToDefaults);
            btnResetStyle.Margin = new Thickness(0, 0, 8, 0);
            _btnApplyStyle = CreatePrimaryButton("应用排版并部署", ApplyStyleAndDeploy);
            footBtns.Children.Add(btnResetStyle);
            footBtns.Children.Add(_btnApplyStyle);
            Grid.SetRow(footBtns, 1);
            g.Children.Add(footBtns);
            return g;
        }

        private static TextBlock CreateSectionCaption(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 15.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                Margin = new Thickness(0, 2, 0, 6)
            };
        }

        private static Grid CreateTwoColGrid(double bottomMargin)
        {
            Grid g = new Grid { Margin = new Thickness(0, 0, 0, bottomMargin) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return g;
        }

        private void AddStepperCell(Grid parent, int row, int col, string label, int min, int max, int step,
            out TextBox box, Func<int> getter, Action<int> setter)
        {
            while (parent.RowDefinitions.Count <= row)
            {
                parent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }
            UIElement field = BuildStepperField(label, min, max, step, out box, getter, setter);
            FrameworkElement fe = field as FrameworkElement;
            if (fe != null) fe.Margin = new Thickness(0, 0, 0, 6);
            Grid.SetRow(field, row);
            Grid.SetColumn(field, col);
            parent.Children.Add(field);
        }

        private UIElement BuildStepperField(string label, int min, int max, int step, out TextBox box,
            Func<int> getter, Action<int> setter)
        {
            StackPanel wrap = new StackPanel();
            wrap.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 14,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(1, 0, 0, 3)
            });

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(30) });

            TextBox tb = new TextBox
            {
                FontSize = 15,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                Height = 30,
                Padding = new Thickness(2, 0, 2, 0)
            };
            PageUi.SetFlatCorners(tb, true);

            Action<int> commitIfChanged = delegate(int newVal)
            {
                int clamped = Math.Max(min, Math.Min(max, newVal));
                if (clamped != getter())
                {
                    setter(clamped);
                    MarkStyleDirtyAndPreview();
                }
            };

            Action<int> applyDelta = delegate(int delta)
            {
                int cur;
                if (!int.TryParse((tb.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out cur))
                {
                    cur = getter();
                }
                int next = Math.Max(min, Math.Min(max, cur + delta));
                tb.Text = next.ToString(CultureInfo.InvariantCulture);
            };

            Button btnMinus = CreateStepperStepButton("−", true, delegate { applyDelta(-step); });
            Button btnPlus = CreateStepperStepButton("+", false, delegate { applyDelta(step); });

            tb.TextChanged += delegate
            {
                if (_suppressStyleEvents) return;
                int v;
                if (int.TryParse((tb.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                {
                    commitIfChanged(v);
                }
            };
            tb.LostFocus += delegate
            {
                int v;
                if (!int.TryParse((tb.Text ?? "").Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v))
                {
                    v = getter();
                }
                v = Math.Max(min, Math.Min(max, v));
                string norm = v.ToString(CultureInfo.InvariantCulture);
                if (tb.Text != norm)
                {
                    _suppressStyleEvents = true;
                    tb.Text = norm;
                    _suppressStyleEvents = false;
                }
                commitIfChanged(v);
            };

            Grid.SetColumn(btnMinus, 0);
            Grid.SetColumn(tb, 1);
            Grid.SetColumn(btnPlus, 2);
            row.Children.Add(btnMinus);
            row.Children.Add(tb);
            row.Children.Add(btnPlus);
            wrap.Children.Add(row);

            box = tb;
            return wrap;
        }

        private static Button CreateStepperStepButton(string text, bool left, Action onClick)
        {
            var btn = CreateRoleButton(text, left ? "StepLeft" : "StepRight", new Thickness(0), onClick);
            btn.Height = 30;
            btn.FontWeight = FontWeights.SemiBold;
            return btn;
        }

        private void SyncFontPresetDropdown()
        {
            if (_cmbFontPreset == null) return;
            bool prevSuppress = _suppressStyleEvents;
            _suppressStyleEvents = true;
            int matched = -1;
            for (int i = 0; i < WeaselStyleSettings.FontPresets.Length; i++)
            {
                FontPresetItem preset = WeaselStyleSettings.FontPresets[i];
                if (string.Equals(preset.MainFontFace, _styleSettings.FontFace, StringComparison.OrdinalIgnoreCase)
                    && string.Equals(preset.SecondaryFontFace, _styleSettings.LabelFontFace, StringComparison.OrdinalIgnoreCase))
                {
                    matched = i;
                    break;
                }
            }
            _cmbFontPreset.SelectedIndex = matched >= 0 ? matched : (_cmbFontPreset.Items.Count - 1);
            _suppressStyleEvents = prevSuppress;
        }

        private void LoadStyleSettingsToUi()
        {
            if (_txtFontFace == null) return;
            _suppressStyleEvents = true;
            _txtFontFace.Text = _styleSettings.FontFace ?? WeaselStyleSettings.DefaultWin11MainFont;
            _txtLabelFontFace.Text = _styleSettings.LabelFontFace ?? WeaselStyleSettings.DefaultSecondaryFont;
            _chkHorizontal.IsChecked = _styleSettings.Horizontal;
            _chkInlinePreedit.IsChecked = _styleSettings.InlinePreedit;

            _txtFontPoint.Text = _styleSettings.FontPoint.ToString(CultureInfo.InvariantCulture);
            _txtLabelFontPoint.Text = _styleSettings.LabelFontPoint.ToString(CultureInfo.InvariantCulture);
            _txtCommentFontPoint.Text = _styleSettings.CommentFontPoint.ToString(CultureInfo.InvariantCulture);
            _txtCandSpacing.Text = _styleSettings.CandidateSpacing.ToString(CultureInfo.InvariantCulture);
            _txtHiliteSpacing.Text = _styleSettings.HiliteSpacing.ToString(CultureInfo.InvariantCulture);
            _txtLineSpacing.Text = _styleSettings.LineSpacing.ToString(CultureInfo.InvariantCulture);
            _txtPreeditSpacing.Text = _styleSettings.Spacing.ToString(CultureInfo.InvariantCulture);
            _txtMarginX.Text = _styleSettings.MarginX.ToString(CultureInfo.InvariantCulture);
            _txtMarginY.Text = _styleSettings.MarginY.ToString(CultureInfo.InvariantCulture);
            _txtHilitePadX.Text = _styleSettings.HilitePaddingX.ToString(CultureInfo.InvariantCulture);
            _txtHilitePadY.Text = _styleSettings.HilitePaddingY.ToString(CultureInfo.InvariantCulture);
            _txtCornerRadius.Text = _styleSettings.CornerRadius.ToString(CultureInfo.InvariantCulture);
            _txtRoundCorner.Text = _styleSettings.RoundCorner.ToString(CultureInfo.InvariantCulture);
            _txtBorderWidth.Text = _styleSettings.BorderWidth.ToString(CultureInfo.InvariantCulture);
            _txtShadowRadius.Text = _styleSettings.ShadowRadius.ToString(CultureInfo.InvariantCulture);

            SyncFontPresetDropdown();
            _suppressStyleEvents = false;
        }

        private FontFamily GetCachedMainPreviewFont(string fontFace)
        {
            string key = fontFace ?? "";
            if (_cachedMainFontFamily == null || !string.Equals(_cachedMainFontStr, key, StringComparison.Ordinal))
            {
                _cachedMainFontStr = key;
                _cachedMainFontFamily = WeaselStyleSettings.ResolvePreviewFontFamily(key, Theme.UiFont);
            }
            return _cachedMainFontFamily;
        }

        private FontFamily GetCachedLabelPreviewFont(string fontFace, FontFamily fallback)
        {
            string key = fontFace ?? "";
            if (_cachedLblFontFamily == null || !string.Equals(_cachedLblFontStr, key, StringComparison.Ordinal))
            {
                _cachedLblFontStr = key;
                _cachedLblFontFamily = WeaselStyleSettings.ResolvePreviewFontFamily(key, fallback);
            }
            return _cachedLblFontFamily;
        }

        private void ApplyStyleToPreviewControls()
        {
            WeaselStyleSettings st = _styleSettings ?? new WeaselStyleSettings();
            FontFamily mainFam = GetCachedMainPreviewFont(st.FontFace);
            FontFamily lblFam = GetCachedLabelPreviewFont(st.LabelFontFace, mainFam);
            double mainSize = ClampDouble(st.FontPoint, 9, 22);
            double lblSize = ClampDouble(st.LabelFontPoint, 8, 20);
            double cmtSize = ClampDouble(st.CommentFontPoint, 8, 18);

            if (!ReferenceEquals(_pvHiliteText.FontFamily, mainFam))
            {
                _pvPreeditText.FontFamily = mainFam;
                _pvHiliteText.FontFamily = mainFam;
                _pvCand2Text.FontFamily = mainFam;
                _pvCand3Text.FontFamily = mainFam;
            }
            _pvPreeditText.FontSize = mainSize;
            _pvHiliteText.FontSize = mainSize;
            _pvCand2Text.FontSize = mainSize;
            _pvCand3Text.FontSize = mainSize;

            if (!ReferenceEquals(_pvHiliteLbl.FontFamily, lblFam))
            {
                _pvHiliteLbl.FontFamily = lblFam;
                _pvCand2Lbl.FontFamily = lblFam;
                _pvCand3Lbl.FontFamily = lblFam;
                _pvHiliteComment.FontFamily = lblFam;
            }
            _pvHiliteLbl.FontSize = lblSize;
            _pvCand2Lbl.FontSize = lblSize;
            _pvCand3Lbl.FontSize = lblSize;
            _pvHiliteComment.FontSize = cmtSize;

            _pvCard.CornerRadius = new CornerRadius(ClampDouble(st.CornerRadius, 0, 20));
            _pvCard.BorderThickness = new Thickness(ClampDouble(st.BorderWidth, 0, 4));
            _pvCard.Padding = new Thickness(
                ClampDouble(st.MarginX, 4, 22),
                ClampDouble(st.MarginY, 3, 16),
                ClampDouble(st.MarginX, 4, 22),
                ClampDouble(st.MarginY, 3, 16));

            _pvHiliteBox.CornerRadius = new CornerRadius(ClampDouble(st.RoundCorner, 0, 18));
            double hPadX = ClampDouble(st.HilitePaddingX, 2, 16);
            double hPadY = ClampDouble(st.HilitePaddingY, 1, 12);
            _pvHiliteBox.Padding = new Thickness(hPadX, hPadY, hPadX, hPadY);
            _pvMarkBar.Height = ClampDouble(mainSize, 10, 20);

            double lblGap = ClampDouble(st.HiliteSpacing * 0.7, 2, 18);
            _pvHiliteLbl.Margin = new Thickness(0, 0, lblGap, 0);
            _pvCand2Lbl.Margin = new Thickness(0, 0, lblGap, 0);
            _pvCand3Lbl.Margin = new Thickness(0, 0, lblGap, 0);

            _pvPreeditRow.Visibility = st.InlinePreedit ? Visibility.Collapsed : Visibility.Visible;
            _pvPreeditRow.Margin = new Thickness(0, 0, 0, ClampDouble(st.Spacing * 0.55, 2, 18));

            if (st.Horizontal)
            {
                _pvCandPanel.Orientation = Orientation.Horizontal;
                double candGap = ClampDouble(st.CandidateSpacing * 0.65, 4, 30);
                _pvHiliteBox.Margin = new Thickness(0, 0, candGap, 0);
                _pvCand2Panel.Margin = new Thickness(0, 0, candGap, 0);
                _pvCand3Panel.Margin = new Thickness(0);
            }
            else
            {
                _pvCandPanel.Orientation = Orientation.Vertical;
                double rowGap = ClampDouble(st.CandidateSpacing * 0.25 + st.LineSpacing * 0.12, 2, 18);
                _pvHiliteBox.Margin = new Thickness(0, 0, 0, rowGap);
                _pvCand2Panel.Margin = new Thickness(hPadX, 0, 0, rowGap);
                _pvCand3Panel.Margin = new Thickness(hPadX, 0, 0, 0);
            }
        }

        private void MarkStyleDirtyAndPreview()
        {
            _styleDirty = true;
            UpdateDirtyIndicators();
            RenderCurrentPreview();
        }

        private void ResetStyleToDefaults()
        {
            _styleSettings.ResetToDefaults();
            LoadStyleSettingsToUi();
            _styleDirty = true;
            RenderCurrentPreview();
            SetStatus("已恢复默认字体与排版参数（点击「应用排版并部署」或右下角保存生效）", Theme.Accent);
        }

        private void ApplyStyleAndDeploy()
        {
            if (RimePaths.IsDeploying)
            {
                SetStatus("正在部署中，请稍候再操作", Theme.Accent);
                return;
            }
            if (!TryCommitPendingSkinChanges(false)) return;
            try
            {
                _weaselFile.Save(FormatWeasel(true));
                _skinsDirty = false;
                _styleDirty = false;
            }
            catch (Exception ex)
            {
                AppLog.Write("ManagerWindow.ApplyStyleAndDeploy", ex);
                SetStatus("保存排版设置失败：" + ex.Message, Theme.Danger);
                return;
            }
            TriggerDeployAsync("已保存字体与排版设置，正在重新部署小狼毫...");
        }
    }
}

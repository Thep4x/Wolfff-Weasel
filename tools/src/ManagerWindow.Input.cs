using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace RimeBar
{
    public partial class ManagerWindow
    {
        private InputConfig _input;
        private bool _inputDirty;
        private bool _suppressInputEvents;

        private List<ScenePreset> _scenePresets = new List<ScenePreset>();
        private string _selectedSceneId;
        private UniformGrid _sceneGrid;
        private TextBlock _sceneCountLabel, _sceneHintLabel;
        private Button _btnSceneOverwrite, _btnSceneAdd, _btnSceneEdit, _btnSceneDelete, _btnSceneReset;

        private CheckBox _emoji, _kao, _native, _smartDigitPunct, _wordCompletion, _userDict, _enUserDict,
            _searchSingleChar, _commaPage, _expandMenu, _alternateMenu, _guard;
        private CheckBox _bracketPage, _enableSentence, _cnEnCompletion, _customPhraseCompletion;

        private readonly Choice _pages = new Choice(), _language = new Choice(), _punct = new Choice(),
            _traditional = new Choice(), _fullShape = new Choice(), _reduceEnglish = new Choice();
        private readonly Choice _longWordCount = new Choice(), _longWordIdx = new Choice(),
            _reduceEnglishIdx = new Choice(), _enQuality = new Choice(),
            _maxSentences = new Choice(), _tradTips = new Choice();
        private OptionCombo _left, _right, _capsLock, _returnKey, _tradOpencc;
        private OptionCombo _controlLeft, _controlRight, _selectCharKey;

        private TextBox _txtDateKey, _txtTimeKey, _txtWeekKey, _txtDateTimeKey, _txtTimestampKey, _txtLunarKey, _txtUuidKey;
        private StackPanel _advBody;
        private Button _btnAdvToggle, _btnAdvReset;
        private TextBlock _advTitleLabel, _advSummaryLabel;
        private bool _advExpanded;

        // Compact segmented selector for 3- to 5-option settings.
        private sealed class Choice : UniformGrid
        {
            public string Value { get; private set; }
            public Choice() { Rows = 1; Margin = new Thickness(0); }

            public void Init(Action<string> changed, params string[] pairs)
            {
                int count = pairs.Length / 2;
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    int idx = i / 2;
                    string id = pairs[i];
                    Button b = CreateRoleButton(pairs[i + 1], "Tab", new Thickness(4, 4, 4, 4), delegate { Select(id); changed(id); });
                    b.FontSize = 15;
                    b.Tag = id;
                    double leftM = idx == 0 ? 0 : 1.5;
                    double rightM = idx == count - 1 ? 0 : 1.5;
                    b.Margin = new Thickness(leftM, 0, rightM, 0);
                    Children.Add(b);
                }
            }

            public void Select(string value)
            {
                Value = value;
                foreach (Button b in Children)
                {
                    PageUi.SetSelected(b, string.Equals((string)b.Tag, value, StringComparison.Ordinal));
                }
            }
        }

        private sealed class OptionEntry
        {
            public readonly string Id;
            public readonly string Label;
            public readonly bool IsCustom;
            public OptionEntry(string id, string label, bool isCustom)
            {
                Id = id;
                Label = label;
                IsCustom = isCustom;
            }
            public override string ToString() { return Label; }
        }

        // Compact dropdown preserving unknown custom YAML values without clobbering them.
        private sealed class OptionCombo
        {
            public readonly ComboBox Control;
            private readonly List<OptionEntry> _builtIn = new List<OptionEntry>();
            private bool _suppress;
            public string Value { get; private set; }

            public OptionCombo(Action changed, params string[] pairs)
            {
                Control = new ComboBox
                {
                    FontSize = 15,
                    Padding = new Thickness(8, 4, 4, 4),
                    MinHeight = 32,
                    VerticalContentAlignment = VerticalAlignment.Center
                };
                for (int i = 0; i < pairs.Length; i += 2)
                {
                    OptionEntry entry = new OptionEntry(pairs[i], pairs[i + 1], false);
                    _builtIn.Add(entry);
                    Control.Items.Add(entry);
                }
                Control.SelectionChanged += delegate
                {
                    if (_suppress) return;
                    OptionEntry sel = Control.SelectedItem as OptionEntry;
                    if (sel != null)
                    {
                        Value = sel.Id;
                        if (changed != null) changed();
                    }
                };
            }

            public void Select(string id)
            {
                _suppress = true;
                try
                {
                    Value = id;
                    for (int i = Control.Items.Count - 1; i >= 0; i--)
                    {
                        OptionEntry e = Control.Items[i] as OptionEntry;
                        if (e != null && e.IsCustom) Control.Items.RemoveAt(i);
                    }
                    OptionEntry match = null;
                    foreach (OptionEntry e in _builtIn)
                    {
                        if (string.Equals(e.Id, id, StringComparison.Ordinal))
                        {
                            match = e;
                            break;
                        }
                    }
                    if (match == null && !string.IsNullOrEmpty(id))
                    {
                        match = new OptionEntry(id, "自定义 (" + id + ")", true);
                        Control.Items.Add(match);
                    }
                    Control.SelectedItem = match;
                }
                finally
                {
                    _suppress = false;
                }
            }
        }

        private static Button CreateTinyActionButton(string text, string role, string tooltip, Action onClick)
        {
            Button b = CreateRoleButton(text, role, new Thickness(9, 3.5, 9, 3.5), onClick);
            b.FontSize = 14;
            b.ToolTip = tooltip;
            b.Margin = new Thickness(5, 0, 0, 0);
            return b;
        }

        private static ContentControl CreateCompactCard(string title, UIElement headerRight, UIElement body, Thickness margin)
        {
            StackPanel sp = new StackPanel();
            DockPanel hdr = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            if (headerRight != null)
            {
                DockPanel.SetDock(headerRight, Dock.Right);
                hdr.Children.Add(headerRight);
            }
            hdr.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                VerticalAlignment = VerticalAlignment.Center
            });
            sp.Children.Add(hdr);
            sp.Children.Add(body);
            return CreateThemedCard(sp, new Thickness(12, 9, 12, 9), margin);
        }

        private static void AddInlineRow(StackPanel parent, string label, UIElement control, string tooltip)
        {
            Grid row = new Grid { Margin = new Thickness(0, 2, 0, 2) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(94) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            TextBlock tb = new TextBlock
            {
                Text = label,
                FontSize = 15,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = tooltip
            };
            Grid.SetColumn(tb, 0);
            Grid.SetColumn(control, 1);
            row.Children.Add(tb);
            row.Children.Add(control);
            parent.Children.Add(row);
        }

        private static CheckBox CreateCompactCheckBox(string label, string tooltip)
        {
            return new CheckBox
            {
                Content = label,
                FontSize = 15,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 3, 0, 3),
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = tooltip
            };
        }

        private TextBox CreateTriggerBox(string label, string defaultVal, Grid grid, int row, int col, string tooltip)
        {
            StackPanel cell = new StackPanel { Margin = new Thickness(col == 0 ? 0 : 8, 2, 0, 4) };
            cell.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 14,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(1, 0, 0, 3),
                ToolTip = tooltip
            });
            TextBox tb = CreateStyledTextBox("默认 " + defaultVal, 0);
            tb.FontSize = 14.5;
            tb.MaxLength = 16;
            tb.Padding = new Thickness(7, 4, 7, 4);
            tb.ToolTip = tooltip;
            tb.TextChanged += delegate { InputChanged(null); };
            cell.Children.Add(tb);
            Grid.SetRow(cell, row);
            Grid.SetColumn(cell, col);
            grid.Children.Add(cell);
            return tb;
        }

        private ScrollViewer BuildInputTab()
        {
            StackPanel body = new StackPanel();

            // 1. Customizable Scene Modes (5 per row, max 10 presets + persistent "+ 新建场景" card when < 10)
            StackPanel sceneActions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnSceneOverwrite = CreateTinyActionButton("覆盖保存", "Secondary", "将当前输入配置覆盖保存到选中的场景", OverwriteSelectedScene);
            _btnSceneEdit = CreateTinyActionButton("编辑", "Secondary", "修改选中场景的名称与备注", EditSelectedScene);
            _btnSceneDelete = CreateTinyActionButton("删除", "Danger", "删除选中的场景模式", DeleteSelectedScene);
            _btnSceneReset = CreateTinyActionButton("恢复默认", "Secondary", "恢复为 4 套默认场景模式", ResetDefaultScenes);
            sceneActions.Children.Add(_btnSceneOverwrite);
            sceneActions.Children.Add(_btnSceneEdit);
            sceneActions.Children.Add(_btnSceneDelete);
            sceneActions.Children.Add(_btnSceneReset);

            DockPanel sceneHeaderLeft = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
            TextBlock sceneTitle = new TextBlock
            {
                Text = "场景模式",
                FontSize = 17,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(sceneTitle, Dock.Left);
            sceneHeaderLeft.Children.Add(sceneTitle);

            _sceneCountLabel = new TextBlock
            {
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(7, 0, 0, 0)
            };
            DockPanel.SetDock(_sceneCountLabel, Dock.Left);
            sceneHeaderLeft.Children.Add(_sceneCountLabel);

            _sceneHintLabel = new TextBlock
            {
                FontSize = 14,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 6, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            sceneHeaderLeft.Children.Add(_sceneHintLabel);

            StackPanel sceneCardBody = new StackPanel();
            DockPanel sceneHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(sceneActions, Dock.Right);
            sceneHeader.Children.Add(sceneActions);
            sceneHeader.Children.Add(sceneHeaderLeft);
            sceneCardBody.Children.Add(sceneHeader);

            _sceneGrid = new UniformGrid { Columns = 5, Margin = new Thickness(-2.5, 0, -2.5, 0) };
            sceneCardBody.Children.Add(_sceneGrid);
            body.Children.Add(CreateThemedCard(sceneCardBody, new Thickness(12, 9, 12, 9), new Thickness(0, 0, 0, 8)));

            // 2. Two-column core configuration: Input State & Candidates | Keys & Paging
            Grid middle = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            middle.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel stateCol = new StackPanel();
            _language.Init(InputChanged, "remember", "记忆", "0", "中文", "1", "英文");
            _punct.Init(InputChanged, "remember", "记忆", "0", "中文", "1", "英文");
            _traditional.Init(InputChanged, "remember", "记忆", "0", "简体", "1", "繁体");
            _fullShape.Init(InputChanged, "remember", "记忆", "0", "半角", "1", "全角");
            _tradOpencc = new OptionCombo(delegate { InputChanged(null); },
                "s2t.json", "通用繁体（默认）",
                "s2tw.json", "台湾正体",
                "s2twp.json", "台湾正体（含惯用词）",
                "s2hk.json", "香港繁体");
            _pages.Init(InputChanged, "5", "5", "6", "6", "7", "7", "8", "8", "9", "9");
            _reduceEnglish.Init(InputChanged, "custom", "均衡", "all", "中文优先", "none", "英文优先");

            AddInlineRow(stateCol, "初始语言", _language, "切换新窗口或重启后的默认中英文状态");
            AddInlineRow(stateCol, "默认标点", _punct, "切换新窗口或重启后的默认中/英文标点状态");
            AddInlineRow(stateCol, "默认简繁", _traditional, "默认输出简体或繁体中文");
            AddInlineRow(stateCol, "默认全半角", _fullShape, "默认半角或全角字符");
            AddInlineRow(stateCol, "繁体标准", _tradOpencc.Control, "开启繁体模式时使用的 OpenCC 转换标准");
            AddInlineRow(stateCol, "每页候选", _pages, "候选窗每页显示的候选词个数");
            AddInlineRow(stateCol, "英文降频", _reduceEnglish, "调整 3–4 字母短英文词与中文拼音冲突时的排序策略");

            ContentControl leftCard = CreateCompactCard("输入状态与候选", null, stateCol, new Thickness(0));
            Grid.SetColumn(leftCard, 0);
            middle.Children.Add(leftCard);

            StackPanel keysCol = new StackPanel();
            string[] shiftActions = {
                "commit_code", "上屏编码切英",
                "commit_text", "上屏候选切英",
                "inline_ascii", "临时英文（回车回中）",
                "clear", "清码切英",
                "noop", "不切换"
            };
            _left = new OptionCombo(delegate { InputChanged(null); }, shiftActions);
            _right = new OptionCombo(delegate { InputChanged(null); }, shiftActions);
            _capsLock = new OptionCombo(delegate { InputChanged(null); },
                "upper", "切换大小写（默认）",
                "clear", "切中英（清码）",
                "commit_code", "切中英（上屏编码）",
                "commit_text", "切中英（上屏候选）");
            _returnKey = new OptionCombo(delegate { InputChanged(null); },
                "commit_raw_input", "上屏原始编码（默认）",
                "confirm", "上屏首选候选词",
                "commit_script_text", "上屏分词拼音",
                "cancel", "清除输入编码");

            AddInlineRow(keysCol, "左 Shift", _left.Control, "打字时单按左 Shift 的行为");
            AddInlineRow(keysCol, "右 Shift", _right.Control, "打字时单按右 Shift 的行为");
            AddInlineRow(keysCol, "Caps Lock", _capsLock.Control, "按 Caps Lock 时切换系统大小写或切换中英文");
            AddInlineRow(keysCol, "回车键", _returnKey.Control, "正在输入拼音时按 Enter 的行为");

            keysCol.Children.Add(new Border { Height = 1, Background = Theme.Divider, Margin = new Thickness(0, 6, 0, 5) });

            _commaPage = CreateCompactCheckBox("逗号 / 句号（, .）也能翻页", "除 - / = 外，在候选菜单打开时可用 , / . 上下翻页");
            _expandMenu = CreateCompactCheckBox("F4 方案选单直接展开开关", "呼出 F4 方案选单时直接展开各项开关，不折叠");
            _alternateMenu = CreateCompactCheckBox("Ctrl + 反引号（`）也能打开选单", "保留 F4 的同时，恢复雾凇默认的 Ctrl + ` 选单快捷键");
            foreach (CheckBox box in new[] { _commaPage, _expandMenu, _alternateMenu })
            {
                box.Click += delegate { InputChanged(null); };
                keysCol.Children.Add(box);
            }

            ContentControl rightCard = CreateCompactCard("按键与翻页", null, keysCol, new Thickness(0));
            Grid.SetColumn(rightCard, 2);
            middle.Children.Add(rightCard);
            body.Children.Add(middle);

            // 3. Associations, Punctuation & Enhancements (compact 2-column grid)
            StackPanel extraBody = new StackPanel();
            Grid checksGrid = new Grid();
            checksGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            checksGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            checksGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            for (int r = 0; r < 4; r++) checksGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _emoji = CreateCompactCheckBox("默认开启 Emoji 联想", "输入中文词时在候选中附带对应 Emoji");
            _kao = CreateCompactCheckBox("默认开启颜文字联想", "输入中文词时附带「颜文字联想」列表中的颜文字");
            _native = CreateCompactCheckBox("英文状态保留原生 < 和 >", "关闭后英文状态下 < 出《》、> 出》");
            _smartDigitPunct = CreateCompactCheckBox("数字后保留英文标点（3.14 / 12:30）", "在数字后输入 , . : 接数字时自动保留英文标点");
            _wordCompletion = CreateCompactCheckBox("长词自动补全（>4 音节）", "输入超过 4 个音节时自动联想补全长词");
            _searchSingleChar = CreateCompactCheckBox("辅码查词单字优先", "使用反引号 ` 部件辅码查字时优先显示单字");
            _userDict = CreateCompactCheckBox("记忆中文词频（动态调频）", "根据日常输入习惯自动调整常用词顺序；关闭则固定词序");
            _enUserDict = CreateCompactCheckBox("记忆英文词频（英文调频）", "为内置英文词库启用动态调频记忆");

            CheckBox[,] gridBoxes = {
                { _emoji, _kao },
                { _native, _smartDigitPunct },
                { _wordCompletion, _searchSingleChar },
                { _userDict, _enUserDict }
            };
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 2; c++)
                {
                    CheckBox box = gridBoxes[r, c];
                    box.Click += delegate { InputChanged(null); };
                    Grid.SetRow(box, r);
                    Grid.SetColumn(box, c == 0 ? 0 : 2);
                    checksGrid.Children.Add(box);
                }
            }
            extraBody.Children.Add(checksGrid);

            extraBody.Children.Add(new Border { Height = 1, Background = Theme.Divider, Margin = new Thickness(0, 6, 0, 5) });

            TextBlock guardLabel = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            guardLabel.Inlines.Add(new System.Windows.Documents.Run("游戏操作时保护 Shift"));
            guardLabel.Inlines.Add(new System.Windows.Documents.Run("  全局即时生效（全屏游戏无焦点时防误切中文）") { FontSize = 13.5, Foreground = Theme.TextMuted });
            _guard = new CheckBox
            {
                Content = guardLabel,
                FontSize = 15,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 2, 0, 1),
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                ToolTip = "所有场景通用，即时生效（不随场景覆盖）。全屏游戏隐藏鼠标且没有文本焦点时，防止 Shift 从英文切回中文；部分游戏的自绘聊天框无法识别。"
            };
            _guard.IsChecked = LocalPrefs.GetFlag("game_guard", true);
            _guard.Click += delegate
            {
                bool on = _guard.IsChecked == true;
                LocalPrefs.SetFlag("game_guard", on);
                WolfffIpc.Signal(WolfffIpc.ReloadBarEvent);
                SetStatus("已更新游戏保护，仅在本机即时生效", Theme.Success);
            };
            extraBody.Children.Add(_guard);

            body.Children.Add(CreateCompactCard("联想、标点与增强", null, extraBody, new Thickness(0, 0, 0, 8)));

            // 4. Collapsible Detailed & Advanced Tuning Card (20 detailed options)
            body.Children.Add(BuildAdvancedInputCard(shiftActions));

            return new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 4, 0) };
        }

        private ContentControl BuildAdvancedInputCard(string[] shiftActions)
        {
            StackPanel cardStack = new StackPanel();

            DockPanel header = new DockPanel { Cursor = Cursors.Hand, Background = System.Windows.Media.Brushes.Transparent };
            StackPanel headerRight = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnAdvReset = CreateTinyActionButton("恢复进阶默认", "Secondary", "仅将下方 20 项详细调校恢复为雾凇默认值", ResetAdvancedToDefaults);
            _btnAdvReset.Visibility = Visibility.Collapsed;
            _btnAdvToggle = CreateTinyActionButton("展开 ▾", "Secondary", "展开或折叠详细输入调校选项", ToggleAdvancedSection);
            headerRight.Children.Add(_btnAdvReset);
            headerRight.Children.Add(_btnAdvToggle);
            DockPanel.SetDock(headerRight, Dock.Right);
            header.Children.Add(headerRight);

            StackPanel headerLeft = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _advTitleLabel = new TextBlock
            {
                Text = "▶ 详细与高级调校",
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                VerticalAlignment = VerticalAlignment.Center
            };
            _advSummaryLabel = new TextBlock
            {
                Text = "按键进阶 · 候选权重 · 造句 · 内置触发词（20 项）",
                FontSize = 14,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(10, 0, 0, 0),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            headerLeft.Children.Add(_advTitleLabel);
            headerLeft.Children.Add(_advSummaryLabel);
            headerLeft.MouseLeftButtonUp += delegate { ToggleAdvancedSection(); };
            header.Children.Add(headerLeft);
            cardStack.Children.Add(header);

            _advBody = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0) };

            // 4A. Keys & Paging Advanced
            _advBody.Children.Add(CreateAdvSubHeader("按键与翻页进阶"));
            Grid advKeys = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            advKeys.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            advKeys.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            advKeys.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel advKeysL = new StackPanel();
            _controlLeft = new OptionCombo(delegate { InputChanged(null); }, shiftActions);
            _controlRight = new OptionCombo(delegate { InputChanged(null); }, shiftActions);
            AddInlineRow(advKeysL, "左 Ctrl", _controlLeft.Control, "单按左 Ctrl 切换中英文的行为（默认不切换）");
            AddInlineRow(advKeysL, "右 Ctrl", _controlRight.Control, "单按右 Ctrl 切换中英文的行为（默认不切换）");
            Grid.SetColumn(advKeysL, 0);
            advKeys.Children.Add(advKeysL);

            StackPanel advKeysR = new StackPanel();
            _selectCharKey = new OptionCombo(delegate { InputChanged(null); },
                "brackets", "[ 和 ]（默认）",
                "minus_equal", "- 和 =",
                "comma_period", ", 和 .",
                "off", "关闭以词定字");
            AddInlineRow(advKeysR, "以词定字", _selectCharKey.Control, "上屏当前词句首字 / 尾字的快捷键；设为关闭可让 [ ] 直接上屏标点");
            _bracketPage = CreateCompactCheckBox("中括号（[ ]）也能翻页", "在候选菜单打开时用 [ / ] 翻页（建议同时把「以词定字」改为其他键或关闭）");
            _bracketPage.Click += delegate { InputChanged(null); };
            advKeysR.Children.Add(_bracketPage);
            Grid.SetColumn(advKeysR, 2);
            advKeys.Children.Add(advKeysR);
            _advBody.Children.Add(advKeys);

            // 4B. Candidate Ranking & Sentence Tuning
            _advBody.Children.Add(new Border { Height = 1, Background = Theme.Divider, Margin = new Thickness(0, 2, 0, 6) });
            _advBody.Children.Add(CreateAdvSubHeader("候选排序、权重与造句"));

            Grid advCand = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            advCand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            advCand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            advCand.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            StackPanel advCandL = new StackPanel();
            _longWordCount.Init(InputChanged, "1", "1 个", "2", "2 个", "3", "3 个", "4", "4 个");
            _longWordIdx.Init(InputChanged, "2", "第2", "3", "第3", "4", "第4", "5", "第5", "6", "第6");
            _reduceEnglishIdx.Init(InputChanged, "2", "第2", "3", "第3", "4", "第4", "5", "第5");
            AddInlineRow(advCandL, "长词提升数", _longWordCount, "每次候选最多提前展示几个长词（默认 2 个）");
            AddInlineRow(advCandL, "长词插入位", _longWordIdx, "长词优先插入的起始候选位置（默认第 4 位）");
            AddInlineRow(advCandL, "英文降频位", _reduceEnglishIdx, "被降频的短英文词后移到的目标候选位置（默认第 2 位）");
            Grid.SetColumn(advCandL, 0);
            advCand.Children.Add(advCandL);

            StackPanel advCandR = new StackPanel();
            _enQuality.Init(InputChanged, "0.5", "低 0.5", "1.1", "均衡 1.1", "1.5", "高 1.5");
            _maxSentences.Init(InputChanged, "1", "1 句", "2", "2 句", "3", "3 句", "4", "4 句");
            _tradTips.Init(InputChanged, "none", "不显示", "char", "仅单字", "all", "全部");
            AddInlineRow(advCandR, "英文权重", _enQuality, "英文主词库初始权重（拼音为 1.2，英文默认 1.1）");
            AddInlineRow(advCandR, "长句候选数", _maxSentences, "同时给出的长句造句候选数量（默认 1，需新版 librime）");
            AddInlineRow(advCandR, "简繁提示", _tradTips, "开启繁体模式时，是否在候选注释里显示对应原简体字");
            Grid.SetColumn(advCandR, 2);
            advCand.Children.Add(advCandR);
            _advBody.Children.Add(advCand);

            Grid advToggles = new Grid { Margin = new Thickness(0, 2, 0, 8) };
            advToggles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            advToggles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            advToggles.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            advToggles.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            advToggles.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _enableSentence = CreateCompactCheckBox("启用长句自动造句", "允许连续输入多音节自动组句；关闭则按词组逐个上屏");
            _cnEnCompletion = CreateCompactCheckBox("中英混输词自动补全", "输入前缀时自动补全中英混合词（如 B站、Python代码）");
            _customPhraseCompletion = CreateCompactCheckBox("雾凇内置短语自动补全", "为雾凇自带 custom_phrase.txt 启用前缀补全提示");
            foreach (CheckBox b in new[] { _enableSentence, _cnEnCompletion, _customPhraseCompletion })
                b.Click += delegate { InputChanged(null); };
            Grid.SetRow(_enableSentence, 0); Grid.SetColumn(_enableSentence, 0);
            Grid.SetRow(_cnEnCompletion, 0); Grid.SetColumn(_cnEnCompletion, 2);
            Grid.SetRow(_customPhraseCompletion, 1); Grid.SetColumn(_customPhraseCompletion, 0);
            advToggles.Children.Add(_enableSentence);
            advToggles.Children.Add(_cnEnCompletion);
            advToggles.Children.Add(_customPhraseCompletion);
            _advBody.Children.Add(advToggles);

            // 4C. Built-in Utility Trigger Codes
            _advBody.Children.Add(new Border { Height = 1, Background = Theme.Divider, Margin = new Thickness(0, 2, 0, 6) });
            _advBody.Children.Add(CreateAdvSubHeader("内置工具触发词（留空则恢复雾凇默认，避免与常用拼音冲突）"));

            Grid trigGrid = new Grid();
            for (int c = 0; c < 4; c++) trigGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            trigGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            trigGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            _txtDateKey = CreateTriggerBox("日期", "rq", trigGrid, 0, 0, "输入该编码输出当前日期（默认 rq）");
            _txtTimeKey = CreateTriggerBox("时间", "sj", trigGrid, 0, 1, "输入该编码输出当前时间（默认 sj）");
            _txtWeekKey = CreateTriggerBox("星期", "xq", trigGrid, 0, 2, "输入该编码输出当前星期（默认 xq）");
            _txtDateTimeKey = CreateTriggerBox("ISO 时间", "dt", trigGrid, 0, 3, "输入该编码输出 ISO 8601 日期时间（默认 dt）");
            _txtTimestampKey = CreateTriggerBox("时间戳", "ts", trigGrid, 1, 0, "输入该编码输出 10 位 Unix 时间戳（默认 ts）");
            _txtLunarKey = CreateTriggerBox("今日农历", "nl", trigGrid, 1, 1, "输入该编码输出今日农历与节气（默认 nl）");
            _txtUuidKey = CreateTriggerBox("随机 UUID", "uuid", trigGrid, 1, 2, "输入该编码生成随机 UUID（默认 uuid）");

            TextBlock trigHint = new TextBlock
            {
                Text = "仅支持字母、数字及 _ - /\n留空自动使用默认触发词",
                FontSize = 13.5,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(8, 0, 0, 8),
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetRow(trigHint, 1);
            Grid.SetColumn(trigHint, 3);
            trigGrid.Children.Add(trigHint);
            _advBody.Children.Add(trigGrid);

            cardStack.Children.Add(_advBody);
            return CreateThemedCard(cardStack, new Thickness(12, 9, 12, 9), new Thickness(0, 0, 0, 4));
        }

        private static TextBlock CreateAdvSubHeader(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                Margin = new Thickness(0, 0, 0, 4)
            };
        }

        internal void ToggleAdvancedSection()
        {
            SetAdvancedExpanded(!_advExpanded);
        }

        internal void SetAdvancedExpanded(bool expanded)
        {
            _advExpanded = expanded;
            if (_advBody != null) _advBody.Visibility = expanded ? Visibility.Visible : Visibility.Collapsed;
            if (_advTitleLabel != null) _advTitleLabel.Text = expanded ? "▼ 详细与高级调校" : "▶ 详细与高级调校";
            if (_btnAdvToggle != null) _btnAdvToggle.Content = expanded ? "收起 ▴" : "展开 ▾";
            SyncAdvancedSummaryUi(ReadCurrentProfile());
        }

        private void ResetAdvancedToDefaults()
        {
            InputProfile cur = ReadCurrentProfile();
            InputProfile def = new InputProfile();
            cur.ControlLeft = def.ControlLeft;
            cur.ControlRight = def.ControlRight;
            cur.SelectCharKey = def.SelectCharKey;
            cur.BracketPage = def.BracketPage;
            cur.LongWordCount = def.LongWordCount;
            cur.LongWordIdx = def.LongWordIdx;
            cur.ReduceEnglishIdx = def.ReduceEnglishIdx;
            cur.EnQuality = def.EnQuality;
            cur.MaxSentences = def.MaxSentences;
            cur.TradTips = def.TradTips;
            cur.EnableSentence = def.EnableSentence;
            cur.CnEnCompletion = def.CnEnCompletion;
            cur.CustomPhraseCompletion = def.CustomPhraseCompletion;
            cur.DateKey = def.DateKey;
            cur.TimeKey = def.TimeKey;
            cur.WeekKey = def.WeekKey;
            cur.DateTimeKey = def.DateTimeKey;
            cur.TimestampKey = def.TimestampKey;
            cur.LunarKey = def.LunarKey;
            cur.UuidKey = def.UuidKey;
            ApplyProfileToControls(cur);
            InputChanged(null);
            SetStatus("已将详细与高级调校恢复为雾凇默认（保存并重新部署后生效）", Theme.Accent);
        }

        private static string ReadTriggerOrRaw(TextBox tb, string fallback)
        {
            string s = (tb.Text ?? "").Trim();
            return s.Length == 0 ? fallback : s;
        }

        internal bool ValidateInputTriggers(out string error)
        {
            error = null;
            KeyValuePair<string, TextBox>[] checks = new[]
            {
                new KeyValuePair<string, TextBox>("日期触发词", _txtDateKey),
                new KeyValuePair<string, TextBox>("时间触发词", _txtTimeKey),
                new KeyValuePair<string, TextBox>("星期触发词", _txtWeekKey),
                new KeyValuePair<string, TextBox>("ISO 时间触发词", _txtDateTimeKey),
                new KeyValuePair<string, TextBox>("时间戳触发词", _txtTimestampKey),
                new KeyValuePair<string, TextBox>("农历触发词", _txtLunarKey),
                new KeyValuePair<string, TextBox>("UUID 触发词", _txtUuidKey)
            };
            foreach (KeyValuePair<string, TextBox> pair in checks)
            {
                string raw = (pair.Value.Text ?? "").Trim();
                if (raw.Length > 0 && SceneStore.SanitizeTriggerKey(raw, "ok") == null)
                {
                    error = pair.Key + "「" + raw + "」格式无效：仅支持 1–16 位英文字母、数字及 _ - /";
                    return false;
                }
            }
            return true;
        }

        private InputProfile ReadCurrentProfile()
        {
            return new InputProfile
            {
                Page = _pages.Value,
                Left = _left.Value,
                Right = _right.Value,
                CapsLock = _capsLock.Value,
                ReturnKey = _returnKey.Value,
                Language = _language.Value,
                Punct = _punct.Value,
                Traditional = _traditional.Value,
                FullShape = _fullShape.Value,
                TradOpencc = _tradOpencc.Value,
                ReduceEnglish = _reduceEnglish.Value,
                Emoji = _emoji.IsChecked == true,
                Kaomoji = _kao.IsChecked == true,
                Native = _native.IsChecked == true,
                SmartDigitPunct = _smartDigitPunct.IsChecked == true,
                WordCompletion = _wordCompletion.IsChecked == true,
                UserDict = _userDict.IsChecked == true,
                EnUserDict = _enUserDict.IsChecked == true,
                SearchSingleChar = _searchSingleChar.IsChecked == true,
                CommaPage = _commaPage.IsChecked == true,
                ExpandMenu = _expandMenu.IsChecked == true,

                ControlLeft = _controlLeft.Value,
                ControlRight = _controlRight.Value,
                SelectCharKey = _selectCharKey.Value,
                BracketPage = _bracketPage.IsChecked == true,
                LongWordCount = _longWordCount.Value,
                LongWordIdx = _longWordIdx.Value,
                ReduceEnglishIdx = _reduceEnglishIdx.Value,
                EnQuality = _enQuality.Value,
                MaxSentences = _maxSentences.Value,
                TradTips = _tradTips.Value,
                EnableSentence = _enableSentence.IsChecked == true,
                CnEnCompletion = _cnEnCompletion.IsChecked == true,
                CustomPhraseCompletion = _customPhraseCompletion.IsChecked == true,
                DateKey = ReadTriggerOrRaw(_txtDateKey, "rq"),
                TimeKey = ReadTriggerOrRaw(_txtTimeKey, "sj"),
                WeekKey = ReadTriggerOrRaw(_txtWeekKey, "xq"),
                DateTimeKey = ReadTriggerOrRaw(_txtDateTimeKey, "dt"),
                TimestampKey = ReadTriggerOrRaw(_txtTimestampKey, "ts"),
                LunarKey = ReadTriggerOrRaw(_txtLunarKey, "nl"),
                UuidKey = ReadTriggerOrRaw(_txtUuidKey, "uuid")
            };
        }

        private void ApplyProfileToControls(InputProfile p)
        {
            _suppressInputEvents = true;
            try
            {
                _pages.Select(p.Page);
                _left.Select(p.Left);
                _right.Select(p.Right);
                _capsLock.Select(p.CapsLock);
                _returnKey.Select(p.ReturnKey);
                _language.Select(p.Language);
                _punct.Select(p.Punct);
                _traditional.Select(p.Traditional);
                _fullShape.Select(p.FullShape);
                _tradOpencc.Select(p.TradOpencc);
                _reduceEnglish.Select(p.ReduceEnglish);
                _emoji.IsChecked = p.Emoji;
                if (_input == null || _input.CanEditKaomoji) _kao.IsChecked = p.Kaomoji;
                _native.IsChecked = p.Native;
                _smartDigitPunct.IsChecked = p.SmartDigitPunct;
                _wordCompletion.IsChecked = p.WordCompletion;
                _userDict.IsChecked = p.UserDict;
                _enUserDict.IsChecked = p.EnUserDict;
                _searchSingleChar.IsChecked = p.SearchSingleChar;
                if (_input == null || _input.CanEditCommaPage)
                {
                    _commaPage.IsChecked = p.CommaPage;
                    _bracketPage.IsChecked = p.BracketPage;
                }
                _expandMenu.IsChecked = p.ExpandMenu;

                _controlLeft.Select(p.ControlLeft);
                _controlRight.Select(p.ControlRight);
                _selectCharKey.Select(p.SelectCharKey);
                _longWordCount.Select(p.LongWordCount);
                _longWordIdx.Select(p.LongWordIdx);
                _reduceEnglishIdx.Select(p.ReduceEnglishIdx);
                _enQuality.Select(p.EnQuality);
                _maxSentences.Select(p.MaxSentences);
                _tradTips.Select(p.TradTips);
                _enableSentence.IsChecked = p.EnableSentence;
                _cnEnCompletion.IsChecked = p.CnEnCompletion;
                _customPhraseCompletion.IsChecked = p.CustomPhraseCompletion;
                _txtDateKey.Text = p.DateKey == "rq" ? "" : p.DateKey;
                _txtTimeKey.Text = p.TimeKey == "sj" ? "" : p.TimeKey;
                _txtWeekKey.Text = p.WeekKey == "xq" ? "" : p.WeekKey;
                _txtDateTimeKey.Text = p.DateTimeKey == "dt" ? "" : p.DateTimeKey;
                _txtTimestampKey.Text = p.TimestampKey == "ts" ? "" : p.TimestampKey;
                _txtLunarKey.Text = p.LunarKey == "nl" ? "" : p.LunarKey;
                _txtUuidKey.Text = p.UuidKey == "uuid" ? "" : p.UuidKey;
            }
            finally
            {
                _suppressInputEvents = false;
            }
        }

        private void LoadInput(InputConfig input)
        {
            _input = input;
            _scenePresets = SceneStore.Load();
            _alternateMenu.Visibility = input.CanEditHotkeys ? Visibility.Visible : Visibility.Collapsed;
            _alternateMenu.IsChecked = input.AlternateMenu;
            _commaPage.IsEnabled = input.CanEditCommaPage;
            _commaPage.ToolTip = input.CanEditCommaPage
                ? "除 - / = 外，在候选菜单打开时可用 , / . 上下翻页"
                : "当前 default.custom.yaml 的快捷键结构无法自动修改，已禁用";
            _commaPage.IsChecked = input.Profile.CommaPage;
            _bracketPage.IsEnabled = input.CanEditCommaPage;
            _bracketPage.IsChecked = input.Profile.BracketPage;
            _kao.IsEnabled = input.CanEditKaomoji;
            _kao.ToolTip = input.CanEditKaomoji
                ? "输入中文词时附带「颜文字联想」列表中的颜文字"
                : "当前 rime_ice.custom.yaml 中未检测到颜文字开关，已禁用";
            _kao.IsChecked = input.Profile.Kaomoji;
            if (_guard != null) _guard.IsChecked = LocalPrefs.GetFlag("game_guard", true);
            ApplyProfileToControls(input.Profile);
            _selectedSceneId = FindMatchingSceneId(input.Profile);
            RebuildSceneGrid();
            InputChanged(null);
        }

        internal void ReloadInputFromExternalSwitch(string sceneName)
        {
            try
            {
                LoadInput(new InputConfig(RimePaths.GetRimeUserDir()));
                SetStatus("已通过快捷菜单切换至场景「" + sceneName + "」", Theme.Success);
            }
            catch (Exception ex)
            {
                AppLog.Write("ManagerWindow.ReloadInputFromExternalSwitch", ex);
            }
        }

        private string FindMatchingSceneId(InputProfile profile)
        {
            bool includePaging = _input == null || _input.CanEditCommaPage;
            bool includeKao = _input == null || _input.CanEditKaomoji;
            foreach (ScenePreset scene in _scenePresets)
            {
                if (scene.Profile != null && scene.Profile.EqualsProfile(profile, includePaging, includeKao))
                    return scene.Id;
            }
            return null;
        }

        private ScenePreset FindSceneById(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            foreach (ScenePreset scene in _scenePresets)
            {
                if (string.Equals(scene.Id, id, StringComparison.Ordinal)) return scene;
            }
            return null;
        }

        private void RebuildSceneGrid()
        {
            _sceneGrid.Children.Clear();
            _sceneCountLabel.Text = "(" + _scenePresets.Count + "/" + SceneStore.MaxScenes + ")";
            _sceneGrid.Columns = 5;

            foreach (ScenePreset scene in _scenePresets)
            {
                ScenePreset captured = scene;
                Button b = CreateRoleButton("", "Tab", new Thickness(6, 5, 6, 5), delegate { SelectScene(captured.Id); });
                b.Tag = captured.Id;
                b.Margin = new Thickness(2.5, 2.5, 2.5, 2.5);
                b.ToolTip = captured.Profile.BuildTooltip(captured.Name, captured.Note);

                StackPanel stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                TextBlock title = new TextBlock
                {
                    Text = captured.Name,
                    FontSize = 15.5,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                TextBlock sub = new TextBlock
                {
                    Text = captured.DisplayCaption,
                    FontSize = 12.5,
                    Opacity = 0.74,
                    FontWeight = FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 2, 0, 0)
                };
                stack.Children.Add(title);
                stack.Children.Add(sub);
                b.Content = stack;
                _sceneGrid.Children.Add(b);
            }

            // Always show a persistent "+ 新建场景" tile at the end while slots remain (< 10).
            if (_scenePresets.Count < SceneStore.MaxScenes)
            {
                int remaining = SceneStore.MaxScenes - _scenePresets.Count;
                Button addTile = CreateRoleButton("", "Secondary", new Thickness(6, 5, 6, 5), AddNewScene);
                addTile.Margin = new Thickness(2.5, 2.5, 2.5, 2.5);
                addTile.ToolTip = "将当前输入配置另存为新场景（最多 10 套，还可新建 " + remaining + " 套）";
                StackPanel stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
                stack.Children.Add(new TextBlock
                {
                    Text = "+ 新建场景",
                    FontSize = 15,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.Accent,
                    HorizontalAlignment = HorizontalAlignment.Center
                });
                stack.Children.Add(new TextBlock
                {
                    Text = "另存当前 · 余 " + remaining + " 槽",
                    FontSize = 12.5,
                    Opacity = 0.72,
                    FontWeight = FontWeights.Normal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 2, 0, 0)
                });
                addTile.Content = stack;
                _btnSceneAdd = addTile;
                _sceneGrid.Children.Add(addTile);
            }
            else
            {
                _btnSceneAdd = null;
            }

            SyncSceneSelectionUi(ReadCurrentProfile());
        }

        private void SyncAdvancedSummaryUi(InputProfile current)
        {
            if (_advSummaryLabel == null) return;
            int advCount = current.CountAdvancedNonDefaults();
            if (advCount > 0)
            {
                _advSummaryLabel.Text = "已自定义 " + advCount + " 项（按键进阶 · 候选权重 · 内置触发词）";
                _advSummaryLabel.Foreground = Theme.Accent;
            }
            else
            {
                _advSummaryLabel.Text = "按键进阶 · 候选权重 · 造句 · 内置触发词（20 项默认）";
                _advSummaryLabel.Foreground = Theme.TextMuted;
            }
            if (_btnAdvReset != null)
                _btnAdvReset.Visibility = (_advExpanded && advCount > 0) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void SyncSceneSelectionUi(InputProfile current)
        {
            bool includePaging = _input == null || _input.CanEditCommaPage;
            bool includeKao = _input == null || _input.CanEditKaomoji;
            ScenePreset selected = FindSceneById(_selectedSceneId);
            bool exactMatch = selected != null && selected.Profile != null && selected.Profile.EqualsProfile(current, includePaging, includeKao);

            foreach (UIElement el in _sceneGrid.Children)
            {
                Button b = el as Button;
                if (b == null || b == _btnSceneAdd) continue;
                string id = b.Tag as string;
                bool isSel = selected != null && string.Equals(id, selected.Id, StringComparison.Ordinal);
                PageUi.SetSelected(b, isSel);
                StackPanel stack = b.Content as StackPanel;
                if (stack != null && stack.Children.Count > 0)
                {
                    TextBlock title = stack.Children[0] as TextBlock;
                    ScenePreset item = FindSceneById(id);
                    if (title != null && item != null)
                        title.Text = (isSel && !exactMatch) ? (item.Name + " *") : item.Name;
                }
            }

            if (selected == null)
                _sceneHintLabel.Text = _scenePresets.Count < SceneStore.MaxScenes
                    ? "自定义配置，可点末尾「+ 新建场景」保存"
                    : "已存满 10 套，可覆盖或删除现有场景";
            else if (exactMatch)
                _sceneHintLabel.Text = "当前场景：" + selected.Name;
            else
                _sceneHintLabel.Text = "基于「" + selected.Name + "」已调整，可覆盖保存或另存为";

            _btnSceneOverwrite.IsEnabled = selected != null && !exactMatch;
            _btnSceneOverwrite.ToolTip = selected != null
                ? ("将当前输入配置覆盖保存到场景「" + selected.Name + "」")
                : "请先选择一个场景后再覆盖保存";
            _btnSceneEdit.IsEnabled = selected != null;
            _btnSceneDelete.IsEnabled = selected != null;
            SyncAdvancedSummaryUi(current);
        }

        private void SelectScene(string id)
        {
            ScenePreset scene = FindSceneById(id);
            if (scene == null || scene.Profile == null) return;
            _selectedSceneId = scene.Id;
            ApplyProfileToControls(scene.Profile);
            InputChanged(null);
            SetStatus(_inputDirty
                ? ("已切换至场景「" + scene.Name + "」，点击右下角「保存并重新部署」生效")
                : ("当前配置已与场景「" + scene.Name + "」一致"), Theme.Accent);
        }

        private bool PromptSceneMeta(string dialogTitle, string acceptText, string initialName, string initialNote,
            string excludeId, InputProfile previewProfile, out string name, out string note)
        {
            name = null;
            note = null;
            StackPanel panel = new StackPanel();
            panel.Children.Add(new TextBlock
            {
                Text = "场景名称（必填，最多 16 字）",
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(1, 0, 0, 4)
            });
            TextBox nameBox = CreateStyledTextBox("如：办公、英文文档、Markdown", 0);
            nameBox.MaxLength = 16;
            nameBox.Text = initialName ?? "";
            panel.Children.Add(nameBox);

            panel.Children.Add(new TextBlock
            {
                Text = "简短备注（可选，留空自动生成摘要）",
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(1, 10, 0, 4)
            });
            TextBox noteBox = CreateStyledTextBox("留空显示：" + previewProfile.BuildSummary(), 0);
            noteBox.MaxLength = 24;
            noteBox.Text = initialNote ?? "";
            panel.Children.Add(noteBox);

            TextBlock errLabel = new TextBlock
            {
                FontSize = 14,
                Foreground = Theme.Danger,
                Margin = new Thickness(1, 8, 0, 0),
                Visibility = Visibility.Collapsed,
                TextWrapping = TextWrapping.Wrap
            };
            panel.Children.Add(errLabel);

            panel.Loaded += delegate { nameBox.Focus(); nameBox.SelectAll(); };

            string chosenName = null, chosenNote = null;
            bool ok = ShowModalDialog(dialogTitle, panel, acceptText, delegate
            {
                string n = SceneStore.SanitizeText(nameBox.Text, 16);
                if (n.Length == 0)
                {
                    errLabel.Text = "请输入场景名称。";
                    errLabel.Visibility = Visibility.Visible;
                    nameBox.Focus();
                    return false;
                }
                foreach (ScenePreset s in _scenePresets)
                {
                    if (excludeId != null && string.Equals(s.Id, excludeId, StringComparison.Ordinal)) continue;
                    if (string.Equals(s.Name, n, StringComparison.OrdinalIgnoreCase))
                    {
                        errLabel.Text = "已存在同名场景「" + n + "」，请换一个名称。";
                        errLabel.Visibility = Visibility.Visible;
                        nameBox.Focus();
                        nameBox.SelectAll();
                        return false;
                    }
                }
                chosenName = n;
                chosenNote = SceneStore.SanitizeText(noteBox.Text, 24);
                return true;
            }, 430);

            if (!ok) return false;
            name = chosenName;
            note = chosenNote;
            return true;
        }

        private void AddNewScene()
        {
            if (_scenePresets.Count >= SceneStore.MaxScenes)
            {
                SetStatus("最多只能保存 " + SceneStore.MaxScenes + " 套场景模式，请先覆盖或删除现有场景", Theme.Danger);
                return;
            }
            string triggerErr;
            if (!ValidateInputTriggers(out triggerErr))
            {
                SetStatus(triggerErr, Theme.Danger);
                return;
            }
            InputProfile current = ReadCurrentProfile();
            string name, note;
            if (!PromptSceneMeta("保存为新场景模式", "保存场景", "", "", null, current, out name, out note))
                return;
            SaveNewSceneCore(name, note, current);
        }

        internal bool SaveNewSceneCore(string name, string note, InputProfile profile)
        {
            if (_scenePresets.Count >= SceneStore.MaxScenes) return false;
            ScenePreset preset = new ScenePreset
            {
                Id = SceneStore.CreateId(_scenePresets),
                Name = SceneStore.SanitizeText(name, 16),
                Note = SceneStore.SanitizeText(note, 24),
                Profile = profile.Clone()
            };
            if (string.IsNullOrEmpty(preset.Name)) return false;
            _scenePresets.Add(preset);
            try { SceneStore.Save(_scenePresets); }
            catch (Exception ex)
            {
                _scenePresets.Remove(preset);
                SetStatus("保存场景失败：" + ex.Message, Theme.Danger);
                return false;
            }
            _selectedSceneId = preset.Id;
            RebuildSceneGrid();
            SetStatus(_inputDirty
                ? ("✓ 已新建场景「" + preset.Name + "」（当前修改需点击「保存并重新部署」生效）")
                : ("✓ 已新建场景「" + preset.Name + "」"), Theme.Success);
            return true;
        }

        private void OverwriteSelectedScene()
        {
            ScenePreset scene = FindSceneById(_selectedSceneId);
            if (scene == null) return;
            string triggerErr;
            if (!ValidateInputTriggers(out triggerErr))
            {
                SetStatus(triggerErr, Theme.Danger);
                return;
            }
            OverwriteSceneCore(scene.Id, ReadCurrentProfile());
        }

        internal bool OverwriteSceneCore(string id, InputProfile profile)
        {
            ScenePreset scene = FindSceneById(id);
            if (scene == null) return false;
            InputProfile oldProfile = scene.Profile;
            scene.Profile = profile.Clone();
            try { SceneStore.Save(_scenePresets); }
            catch (Exception ex)
            {
                scene.Profile = oldProfile;
                SetStatus("保存场景失败：" + ex.Message, Theme.Danger);
                return false;
            }
            RebuildSceneGrid();
            SetStatus(_inputDirty
                ? ("✓ 已覆盖更新场景「" + scene.Name + "」（当前修改需点击「保存并重新部署」生效）")
                : ("✓ 已覆盖更新场景「" + scene.Name + "」"), Theme.Success);
            return true;
        }

        private void EditSelectedScene()
        {
            ScenePreset scene = FindSceneById(_selectedSceneId);
            if (scene == null) return;
            string name, note;
            if (!PromptSceneMeta("编辑场景模式", "保存", scene.Name, scene.Note, scene.Id, scene.Profile, out name, out note))
                return;
            RenameSceneCore(scene.Id, name, note);
        }

        internal bool RenameSceneCore(string id, string name, string note)
        {
            ScenePreset scene = FindSceneById(id);
            if (scene == null) return false;
            string trimmed = SceneStore.SanitizeText(name, 16);
            if (trimmed.Length == 0) return false;
            string oldName = scene.Name, oldNote = scene.Note;
            scene.Name = trimmed;
            scene.Note = SceneStore.SanitizeText(note, 24);
            try { SceneStore.Save(_scenePresets); }
            catch (Exception ex)
            {
                scene.Name = oldName;
                scene.Note = oldNote;
                SetStatus("保存场景失败：" + ex.Message, Theme.Danger);
                return false;
            }
            RebuildSceneGrid();
            SetStatus("✓ 已更新场景名称为「" + scene.Name + "」", Theme.Success);
            return true;
        }

        private void DeleteSelectedScene()
        {
            ScenePreset scene = FindSceneById(_selectedSceneId);
            if (scene == null) return;
            MessageBoxResult res = MessageBox.Show(
                this,
                "确定要删除场景模式「" + scene.Name + "」吗？\n（仅删除预设，不会修改当前输入配置）",
                "删除场景模式",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);
            if (res != MessageBoxResult.Yes) return;
            DeleteSceneCore(scene.Id);
        }

        internal bool DeleteSceneCore(string id)
        {
            int idx = _scenePresets.FindIndex(delegate(ScenePreset s) { return string.Equals(s.Id, id, StringComparison.Ordinal); });
            if (idx < 0) return false;
            ScenePreset scene = _scenePresets[idx];
            string removedName = scene.Name;
            _scenePresets.RemoveAt(idx);
            try { SceneStore.Save(_scenePresets); }
            catch (Exception ex)
            {
                _scenePresets.Insert(idx, scene);
                SetStatus("删除场景失败：" + ex.Message, Theme.Danger);
                return false;
            }
            _selectedSceneId = FindMatchingSceneId(ReadCurrentProfile());
            RebuildSceneGrid();
            SetStatus("已删除场景「" + removedName + "」", Theme.TextMuted);
            return true;
        }

        private void ResetDefaultScenes()
        {
            MessageBoxResult res = MessageBox.Show(
                this,
                "确定要将场景模式恢复为默认的 4 套（日常 / 编程 / 写作 / 游戏）吗？\n当前所有自定义场景将被替换，但不会影响已保存的输入配置。",
                "恢复默认场景",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);
            if (res != MessageBoxResult.Yes) return;
            ResetDefaultScenesCore();
        }

        internal void ResetDefaultScenesCore()
        {
            try { _scenePresets = SceneStore.ResetDefaults(); }
            catch (Exception ex)
            {
                SetStatus("恢复默认场景失败：" + ex.Message, Theme.Danger);
                return;
            }
            _selectedSceneId = FindMatchingSceneId(ReadCurrentProfile());
            RebuildSceneGrid();
            SetStatus("已恢复为默认 4 套场景模式", Theme.Success);
        }

        private void InputChanged(string unused)
        {
            if (_suppressInputEvents || _input == null) return;
            InputProfile current = ReadCurrentProfile();
            bool includePaging = _input.CanEditCommaPage;
            bool includeKao = _input.CanEditKaomoji;

            ScenePreset selected = FindSceneById(_selectedSceneId);
            if (selected == null || !selected.Profile.EqualsProfile(current, includePaging, includeKao))
            {
                string exact = FindMatchingSceneId(current);
                if (exact != null) _selectedSceneId = exact;
            }
            SyncSceneSelectionUi(current);

            _inputDirty = !_input.Profile.EqualsProfile(current, includePaging, includeKao)
                || (_input.CanEditHotkeys && _input.AlternateMenu != (_alternateMenu.IsChecked == true));
            UpdateDirtyIndicators();
        }
    }
}

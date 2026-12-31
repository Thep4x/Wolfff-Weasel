using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using Microsoft.Win32;

namespace RimeBar
{
    public partial class ManagerWindow
    {
        private ObservableCollection<WeaselSkin> _skins = new ObservableCollection<WeaselSkin>();
        private ICollectionView _skinsView;
        private WeaselSkin _defaultPreviewSkin;
        private WeaselSkin _editingSkin;
        private string _activeLightSkin;
        private string _activeDarkSkin;
        private string _skinFilterGroup = "ALL";
        private bool _suppressSkinEditorEvents;
        private bool _suppressSkinSearchEvents;
        private bool _revertingSkinSelection;
        private bool _skinEditorDirty;
        private bool _isNewSkinDraft;

        private DataGrid _skinGrid;
        private Border _skinEmptyOverlay;
        private TextBlock _lblSkinEmptyTitle;
        private TextBlock _lblSkinEmptyDesc;
        private Button _btnSkinEmptyReset;
        private TextBox _txtSkinSearch;
        private string _skinQuery = "";
        private TextBlock _lblActiveSkins;
        private TextBlock _lblPreviewBadge;
        private TextBlock _lblSkinPropsHint;
        private Button _btnApplySkin;
        private Button _btnSetDarkSkin;
        private Button _btnClearDarkSkin;
        private Button _btnDeleteSkin;
        private Button _btnSaveCurrentSkin;
        private Button _btnSubColorTab;
        private Button _btnSubStyleTab;
        private Button _btnFillDefaultTemplate;
        private Grid _skinSubColorPanel;
        private Grid _skinSubStylePanel;
        private List<Button> _skinFilterChips = new List<Button>();

        // Live candidate-bar preview elements and reusable brushes
        private Border _pvCard;
        private DropShadowEffect _pvShadow;
        private Border _pvPreeditRow;
        private TextBlock _pvPreeditText;
        private StackPanel _pvCandPanel;
        private Border _pvHiliteBox;
        private Border _pvMarkBar;
        private TextBlock _pvHiliteLbl;
        private TextBlock _pvHiliteText;
        private TextBlock _pvHiliteComment;
        private StackPanel _pvCand2Panel;
        private TextBlock _pvCand2Lbl;
        private TextBlock _pvCand2Text;
        private StackPanel _pvCand3Panel;
        private TextBlock _pvCand3Lbl;
        private TextBlock _pvCand3Text;

        private SolidColorBrush _pvBackBrush;
        private SolidColorBrush _pvBorderBrush;
        private SolidColorBrush _pvPreeditBackBrush;
        private SolidColorBrush _pvPreeditTextBrush;
        private SolidColorBrush _pvHiliteBackBrush;
        private SolidColorBrush _pvHiliteBorderBrush;
        private SolidColorBrush _pvMarkBrush;
        private SolidColorBrush _pvHiliteLblBrush;
        private SolidColorBrush _pvHiliteTextBrush;
        private SolidColorBrush _pvHiliteCommentBrush;
        private SolidColorBrush _pvCandLblBrush;
        private SolidColorBrush _pvCandTextBrush;

        // Skin color editor inputs
        private TextBox _txtSkinId;
        private TextBox _txtSkinName;
        private TextBox _txtSkinAuthor;
        private ComboBox _cmbSkinFormat;
        private TextBox _txtSkinProps;

        private Grid BuildSkinsTab()
        {
            _defaultPreviewSkin = SkinStore.CreateDefaultSkinTemplate("default_preview", "默认预览");

            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            // Top bar: search + new/import/export actions
            DockPanel topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _txtSkinSearch = CreateStyledTextBox("搜索皮肤名称、ID 或作者...", 245);
            _txtSkinSearch.TextChanged += OnSkinSearchChanged;
            DockPanel.SetDock(_txtSkinSearch, Dock.Left);
            topRow.Children.Add(_txtSkinSearch);

            StackPanel topBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Button btnNewSkin = CreateSecondaryButton("＋ 新建皮肤", StartNewSkinDraft);
            btnNewSkin.Margin = new Thickness(0, 0, 6, 0);
            Button btnImportFile = CreateSecondaryButton("文件导入...", ImportSkinsFromFile);
            btnImportFile.Margin = new Thickness(0, 0, 6, 0);
            Button btnImportPaste = CreateSecondaryButton("粘贴导入...", ImportSkinsFromPaste);
            btnImportPaste.Margin = new Thickness(0, 0, 6, 0);
            Button btnExportOne = CreateSecondaryButton("导出选中...", ExportSelectedSkin);
            btnExportOne.Margin = new Thickness(0, 0, 6, 0);
            Button btnExportAll = CreateSecondaryButton("导出全部...", ExportAllSkins);

            topBtns.Children.Add(btnNewSkin);
            topBtns.Children.Add(btnImportFile);
            topBtns.Children.Add(btnImportPaste);
            topBtns.Children.Add(btnExportOne);
            topBtns.Children.Add(btnExportAll);
            topRow.Children.Add(topBtns);

            Grid.SetRow(topRow, 0);
            g.Children.Add(topRow);

            // Body: left skin list (with group filter chips & empty state) + right live preview & dual-mode editor
            Grid body = new Grid();
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(390) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            Grid leftCol = new Grid();
            leftCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            leftCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            StackPanel skinChips = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 0, 0, 7)
            };
            skinChips.Children.Add(CreateSkinFilterChip("全部", "ALL", true));
            skinChips.Children.Add(CreateSkinFilterChip("自定义", "CUSTOM", false));
            skinChips.Children.Add(CreateSkinFilterChip("小狼毫默认", "BUILTIN", false));
            Grid.SetRow(skinChips, 0);
            leftCol.Children.Add(skinChips);

            Grid listHost = new Grid();
            _skinGrid = CreateStyledDataGrid();
            _skinGrid.ToolTip = "单击预览或编辑，双击（或按 Enter）直接应用此皮肤并部署";
            _skinGrid.GroupStyle.Add(CreateSkinGroupStyle());
            _skinGrid.Columns.Add(CreateSkinSwatchColumn());
            _skinGrid.Columns.Add(CreateTextColumn("皮肤名称", "DisplayName", new DataGridLength(1, DataGridLengthUnitType.Star)));
            _skinGrid.Columns.Add(CreateTextColumn("状态", "StatusBadge", new DataGridLength(96)));
            _skinGrid.SelectionChanged += OnSkinGridSelectionChanged;
            _skinGrid.MouseDoubleClick += OnSkinGridMouseDoubleClick;
            _skinGrid.PreviewKeyDown += OnSkinGridPreviewKeyDown;
            listHost.Children.Add(_skinGrid);

            _skinEmptyOverlay = BuildSkinEmptyOverlay();
            listHost.Children.Add(_skinEmptyOverlay);

            ContentControl listCard = CreateThemedWell(listHost);
            Grid.SetRow(listCard, 1);
            leftCol.Children.Add(listCard);

            Grid.SetColumn(leftCol, 0);
            body.Children.Add(leftCol);

            Grid rightCol = new Grid();
            rightCol.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rightCol.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            ContentControl previewCard = BuildSkinPreviewCard();
            Grid.SetRow(previewCard, 0);
            rightCol.Children.Add(previewCard);

            ContentControl editorCard = BuildSkinRightEditorCard();
            Grid.SetRow(editorCard, 1);
            rightCol.Children.Add(editorCard);

            Grid.SetColumn(rightCol, 2);
            body.Children.Add(rightCol);

            Grid.SetRow(body, 1);
            g.Children.Add(body);
            SwitchSkinSubTab(0);
            return g;
        }

        private static DataGridRow FindAncestorDataGridRow(DependencyObject source)
        {
            DependencyObject cur = source;
            while (cur != null)
            {
                DataGridRow row = cur as DataGridRow;
                if (row != null) return row;
                if (cur is Visual || cur is System.Windows.Media.Media3D.Visual3D)
                {
                    cur = VisualTreeHelper.GetParent(cur);
                }
                else
                {
                    cur = LogicalTreeHelper.GetParent(cur);
                }
            }
            return null;
        }

        private void OnSkinGridMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton != MouseButton.Left) return;
            DataGridRow row = FindAncestorDataGridRow(e.OriginalSource as DependencyObject);
            if (row == null) return;
            WeaselSkin skin = row.Item as WeaselSkin;
            if (skin == null) return;
            e.Handled = true;
            if (!ReferenceEquals(_skinGrid.SelectedItem, skin))
            {
                _skinGrid.SelectedItem = skin;
            }
            ApplySelectedSkinAsLight();
        }

        private void OnSkinGridPreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None)
            {
                WeaselSkin sel = _skinGrid.SelectedItem as WeaselSkin;
                if (sel != null)
                {
                    e.Handled = true;
                    ApplySelectedSkinAsLight();
                }
            }
        }

        private void SelectSkinSilent(WeaselSkin skin)
        {
            _revertingSkinSelection = true;
            _skinGrid.SelectedItem = skin;
            _revertingSkinSelection = false;
        }

        private void ClearSkinSearchSilent()
        {
            _skinQuery = "";
            if (_txtSkinSearch != null && _txtSkinSearch.Text.Length > 0)
            {
                _suppressSkinSearchEvents = true;
                _txtSkinSearch.Text = "";
                _suppressSkinSearchEvents = false;
            }
        }

        private void RefreshSkinList(WeaselSkin select = null, bool loadEditor = false)
        {
            RefreshActiveSkinBadges();
            UpdateSkinFilterChips();
            if (_skinsView != null) _skinsView.Refresh();
            UpdateSkinEmptyState();
            if (select != null)
            {
                SelectSkinSilent(select);
                _skinGrid.ScrollIntoView(select);
                if (loadEditor) LoadSkinIntoEditor(select);
            }
            else if (loadEditor)
            {
                SelectSkinSilent(null);
                LoadSkinIntoEditor(null);
            }
        }

        private void OnSkinSearchChanged(object sender, TextChangedEventArgs e)
        {
            if (_suppressSkinSearchEvents) return;
            string nextQuery = _txtSkinSearch.Text.Trim();
            if (_skinsView == null)
            {
                _skinQuery = nextQuery;
                return;
            }
            // Auto-stash any uncommitted color edit before filtering may deselect the current row.
            WeaselSkin prev = _editingSkin;
            if (_skinEditorDirty && prev != null && !prev.IsBuiltIn)
            {
                if (!TryCommitEditorToSkin(prev, false))
                {
                    _suppressSkinSearchEvents = true;
                    _txtSkinSearch.Text = _skinQuery;
                    _txtSkinSearch.CaretIndex = _txtSkinSearch.Text.Length;
                    _suppressSkinSearchEvents = false;
                    return;
                }
                SetStatus("已自动暂存对「" + prev.DisplayName + "」的配色修改", Theme.Accent);
            }
            _skinQuery = nextQuery;
            _skinsView.Refresh();
            UpdateSkinEmptyState();

            if (_skinQuery.Length == 0 && _skinGrid.SelectedItem == null && !_isNewSkinDraft && !_skinsView.IsEmpty)
            {
                _skinGrid.SelectedItem = PreferredVisibleSkin();
            }
        }

        private void OnSkinGridSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_revertingSkinSelection) return;
            WeaselSkin sel = _skinGrid.SelectedItem as WeaselSkin;

            // Protect uncommitted edits on an existing custom skin when switching or deselecting rows.
            WeaselSkin prev = _editingSkin;
            if (_skinEditorDirty && prev != null && !prev.IsBuiltIn && !ReferenceEquals(prev, sel))
            {
                if (TryCommitEditorToSkin(prev, false))
                {
                    SetStatus("已自动暂存对「" + prev.DisplayName + "」的配色修改（记得点右下角保存部署）", Theme.Accent);
                }
                else
                {
                    SelectSkinSilent(prev);
                    return;
                }
            }
            else if (_isNewSkinDraft && _skinEditorDirty && sel != null)
            {
                MessageBoxResult res = MessageBox.Show(
                    this,
                    "当前新建皮肤草稿有未保存修改，是否先保存为新皮肤再切换？",
                    "未保存的新建草稿",
                    MessageBoxButton.YesNoCancel,
                    MessageBoxImage.Question);
                if (res == MessageBoxResult.Cancel)
                {
                    SelectSkinSilent(null);
                    return;
                }
                if (res == MessageBoxResult.Yes)
                {
                    WeaselSkin created;
                    if (!TrySaveEditorAsNewSkin(out created))
                    {
                        SelectSkinSilent(null);
                        return;
                    }
                    // Complete the requested switch to the clicked skin after saving the draft.
                    if (FilterSkin(sel))
                    {
                        SelectSkinSilent(sel);
                        _skinGrid.ScrollIntoView(sel);
                        LoadSkinIntoEditor(sel);
                    }
                    return;
                }
            }

            if (sel != null)
            {
                _isNewSkinDraft = false;
                LoadSkinIntoEditor(sel);
            }
            else if (!_isNewSkinDraft)
            {
                LoadSkinIntoEditor(null);
            }
        }

        private Border BuildSkinEmptyOverlay()
        {
            Border overlay = new Border
            {
                Background = Theme.BgWhite,
                Visibility = Visibility.Collapsed,
                Padding = new Thickness(20)
            };
            StackPanel sp = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _lblSkinEmptyTitle = new TextBlock
            {
                Text = "没有找到匹配的皮肤",
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 6)
            };
            _lblSkinEmptyDesc = new TextBlock
            {
                Text = "可以清空搜索条件查看全部，或直接新建一套默认皮肤",
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 12)
            };
            StackPanel btns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _btnSkinEmptyReset = CreateSecondaryButton("显示全部", delegate
            {
                ClearSkinSearchSilent();
                _skinFilterGroup = "ALL";
                WeaselSkin first = _skins.FirstOrDefault(s => s.IsActiveLight) ?? _skins.FirstOrDefault();
                RefreshSkinList(first, true);
            });
            _btnSkinEmptyReset.Margin = new Thickness(0, 0, 8, 0);
            Button btnCreate = CreatePrimaryButton("＋ 新建皮肤", StartNewSkinDraft);
            btns.Children.Add(_btnSkinEmptyReset);
            btns.Children.Add(btnCreate);

            sp.Children.Add(_lblSkinEmptyTitle);
            sp.Children.Add(_lblSkinEmptyDesc);
            sp.Children.Add(btns);
            overlay.Child = sp;
            return overlay;
        }

        private void UpdateSkinEmptyState()
        {
            if (_skinEmptyOverlay == null || _skinsView == null) return;
            bool isEmpty = _skinsView.IsEmpty;
            _skinEmptyOverlay.Visibility = isEmpty ? Visibility.Visible : Visibility.Collapsed;
            if (!isEmpty) return;

            bool hasSearch = _skinQuery.Length != 0;
            if (hasSearch)
            {
                _lblSkinEmptyTitle.Text = "未找到匹配的皮肤";
                _lblSkinEmptyDesc.Text = "可清空搜索关键词，或基于默认模板新建皮肤";
                _btnSkinEmptyReset.Visibility = Visibility.Visible;
            }
            else if (_skinFilterGroup == "CUSTOM")
            {
                _lblSkinEmptyTitle.Text = "暂无自定义皮肤";
                _lblSkinEmptyDesc.Text = "点击下方按钮基于默认模板新建，或切到「小狼毫默认」浏览内置皮肤";
                _btnSkinEmptyReset.Visibility = Visibility.Visible;
            }
            else
            {
                _lblSkinEmptyTitle.Text = "当前列表为空";
                _lblSkinEmptyDesc.Text = "可点击「＋ 新建皮肤」创建默认皮肤，或通过顶部按钮导入 YAML";
                _btnSkinEmptyReset.Visibility = _skinFilterGroup == "ALL" ? Visibility.Collapsed : Visibility.Visible;
            }
        }

        private static DataGridTemplateColumn CreateSkinSwatchColumn()
        {
            DataTemplate dt = new DataTemplate(typeof(WeaselSkin));
            FrameworkElementFactory row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            row.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            row.SetValue(FrameworkElement.MarginProperty, new Thickness(8, 0, 4, 0));

            FrameworkElementFactory dot1 = new FrameworkElementFactory(typeof(Border));
            dot1.SetValue(FrameworkElement.WidthProperty, 13.0);
            dot1.SetValue(FrameworkElement.HeightProperty, 13.0);
            dot1.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            dot1.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            dot1.SetBinding(Border.BackgroundProperty, new Binding("SwatchBack"));
            dot1.SetBinding(Border.BorderBrushProperty, new Binding("SwatchBorder"));
            dot1.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 3, 0));

            FrameworkElementFactory dot2 = new FrameworkElementFactory(typeof(Border));
            dot2.SetValue(FrameworkElement.WidthProperty, 13.0);
            dot2.SetValue(FrameworkElement.HeightProperty, 13.0);
            dot2.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            dot2.SetBinding(Border.BackgroundProperty, new Binding("SwatchHiliteBack"));
            dot2.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 3, 0));

            FrameworkElementFactory dot3 = new FrameworkElementFactory(typeof(Border));
            dot3.SetValue(FrameworkElement.WidthProperty, 13.0);
            dot3.SetValue(FrameworkElement.HeightProperty, 13.0);
            dot3.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            dot3.SetBinding(Border.BackgroundProperty, new Binding("SwatchAccent"));

            row.AppendChild(dot1);
            row.AppendChild(dot2);
            row.AppendChild(dot3);
            dt.VisualTree = row;
            dt.Seal();

            return new DataGridTemplateColumn
            {
                Header = "色板",
                Width = new DataGridLength(62),
                CellTemplate = dt
            };
        }

        private ContentControl BuildSkinPreviewCard()
        {
            StackPanel sp = new StackPanel();

            DockPanel titleRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            StackPanel leftTitle = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            TextBlock lblTitle = new TextBlock
            {
                Text = "实时预览",
                FontSize = 16,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                VerticalAlignment = VerticalAlignment.Center
            };
            _lblPreviewBadge = new TextBlock
            {
                Text = "",
                FontSize = 14,
                Foreground = Theme.Accent,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            leftTitle.Children.Add(lblTitle);
            leftTitle.Children.Add(_lblPreviewBadge);
            DockPanel.SetDock(leftTitle, Dock.Left);
            titleRow.Children.Add(leftTitle);

            _lblActiveSkins = new TextBlock
            {
                Text = "",
                FontSize = 14,
                Foreground = Theme.TextMuted,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            titleRow.Children.Add(_lblActiveSkins);
            sp.Children.Add(titleRow);

            // Neutral backdrop so both light and dark skins stand out clearly
            Border stage = new Border
            {
                Background = Theme.BgMain,
                Padding = new Thickness(12, 8, 12, 10),
                Margin = new Thickness(0, 0, 0, 8)
            };

            stage.SetResourceReference(Border.CornerRadiusProperty, "PageCardRadius");
            _pvBackBrush = new SolidColorBrush(Colors.White);
            _pvBorderBrush = new SolidColorBrush(Color.FromRgb(211, 216, 230));
            _pvPreeditBackBrush = new SolidColorBrush(Colors.Transparent);
            _pvPreeditTextBrush = new SolidColorBrush(Color.FromRgb(92, 108, 224));
            _pvHiliteBackBrush = new SolidColorBrush(Color.FromRgb(226, 230, 248));
            _pvHiliteBorderBrush = new SolidColorBrush(Color.FromRgb(226, 230, 248));
            _pvMarkBrush = new SolidColorBrush(Color.FromRgb(114, 135, 253));
            _pvHiliteLblBrush = new SolidColorBrush(Color.FromRgb(76, 79, 105));
            _pvHiliteTextBrush = new SolidColorBrush(Color.FromRgb(76, 79, 105));
            _pvHiliteCommentBrush = new SolidColorBrush(Color.FromRgb(114, 135, 253));
            _pvCandLblBrush = new SolidColorBrush(Color.FromRgb(76, 79, 105));
            _pvCandTextBrush = new SolidColorBrush(Color.FromRgb(76, 79, 105));

            _pvShadow = new DropShadowEffect
            {
                Color = Theme.ShadowColor,
                Opacity = 0.16,
                BlurRadius = 10,
                ShadowDepth = 3,
                Direction = 270
            };

            _pvCard = new Border
            {
                Background = _pvBackBrush,
                BorderBrush = _pvBorderBrush,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12, 8, 12, 8),
                HorizontalAlignment = HorizontalAlignment.Left,
                Effect = _pvShadow
            };

            StackPanel innerStack = new StackPanel();

            _pvPreeditRow = new Border
            {
                Background = _pvPreeditBackBrush,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(4, 1, 4, 1),
                HorizontalAlignment = HorizontalAlignment.Left,
                Visibility = Visibility.Collapsed
            };
            _pvPreeditText = new TextBlock
            {
                Text = "wu'song",
                FontSize = 14,
                Foreground = _pvPreeditTextBrush
            };
            _pvPreeditRow.Child = _pvPreeditText;
            innerStack.Children.Add(_pvPreeditRow);

            _pvCandPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _pvHiliteBox = new Border
            {
                Background = _pvHiliteBackBrush,
                BorderBrush = _pvHiliteBorderBrush,
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 14, 0)
            };
            StackPanel c1 = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _pvMarkBar = new Border
            {
                Width = 3,
                Height = 14,
                Background = _pvMarkBrush,
                CornerRadius = new CornerRadius(1.5),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            _pvHiliteLbl = new TextBlock { Text = "1", FontSize = 13, Foreground = _pvHiliteLblBrush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            _pvHiliteText = new TextBlock { Text = "雾凇", FontSize = 14, Foreground = _pvHiliteTextBrush, VerticalAlignment = VerticalAlignment.Center };
            _pvHiliteComment = new TextBlock { Text = "ice", FontSize = 12, Foreground = _pvHiliteCommentBrush, Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            c1.Children.Add(_pvMarkBar);
            c1.Children.Add(_pvHiliteLbl);
            c1.Children.Add(_pvHiliteText);
            c1.Children.Add(_pvHiliteComment);
            _pvHiliteBox.Child = c1;
            _pvCandPanel.Children.Add(_pvHiliteBox);

            _pvCand2Panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
            _pvCand2Lbl = new TextBlock { Text = "2", FontSize = 13, Foreground = _pvCandLblBrush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            _pvCand2Text = new TextBlock { Text = "皮肤", FontSize = 14, Foreground = _pvCandTextBrush, VerticalAlignment = VerticalAlignment.Center };
            _pvCand2Panel.Children.Add(_pvCand2Lbl);
            _pvCand2Panel.Children.Add(_pvCand2Text);
            _pvCandPanel.Children.Add(_pvCand2Panel);

            _pvCand3Panel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _pvCand3Lbl = new TextBlock { Text = "3", FontSize = 13, Foreground = _pvCandLblBrush, Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            _pvCand3Text = new TextBlock { Text = "排版", FontSize = 14, Foreground = _pvCandTextBrush, VerticalAlignment = VerticalAlignment.Center };
            _pvCand3Panel.Children.Add(_pvCand3Lbl);
            _pvCand3Panel.Children.Add(_pvCand3Text);
            _pvCandPanel.Children.Add(_pvCand3Panel);

            innerStack.Children.Add(_pvCandPanel);
            _pvCard.Child = innerStack;
            stage.Child = _pvCard;
            sp.Children.Add(stage);

            WrapPanel actions = new WrapPanel();
            _btnApplySkin = CreatePrimaryButton("应用此皮肤并部署", ApplySelectedSkinAsLight);
            _btnApplySkin.Margin = new Thickness(0, 0, 6, 4);
            _btnSetDarkSkin = CreateSecondaryButton("设为深色模式皮肤", ApplySelectedSkinAsDark);
            _btnSetDarkSkin.Margin = new Thickness(0, 0, 6, 4);
            _btnClearDarkSkin = CreateSecondaryButton("取消深色", ClearDarkSkin);
            _btnClearDarkSkin.Margin = new Thickness(0, 0, 6, 4);
            _btnDeleteSkin = CreateDangerButton("删除皮肤", DeleteSelectedSkin);
            _btnDeleteSkin.Margin = new Thickness(0, 0, 0, 4);

            actions.Children.Add(_btnApplySkin);
            actions.Children.Add(_btnSetDarkSkin);
            actions.Children.Add(_btnClearDarkSkin);
            actions.Children.Add(_btnDeleteSkin);
            sp.Children.Add(actions);

            return CreateThemedCard(sp, new Thickness(10, 8, 10, 8), new Thickness(0, 0, 0, 8));
        }

        private ContentControl BuildSkinRightEditorCard()
        {
            Grid outer = new Grid();
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            outer.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            DockPanel subHeader = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            StackPanel subTabs = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            _btnSubColorTab = CreateSubTabButton("配色编辑", delegate { SwitchSkinSubTab(0); });
            _btnSubColorTab.Margin = new Thickness(0, 0, 6, 0);
            _btnSubStyleTab = CreateSubTabButton("字体与排版（字号/字距/行距/圆角）", delegate { SwitchSkinSubTab(1); });
            subTabs.Children.Add(_btnSubColorTab);
            subTabs.Children.Add(_btnSubStyleTab);
            DockPanel.SetDock(subTabs, Dock.Left);
            subHeader.Children.Add(subTabs);

            _btnFillDefaultTemplate = CreateSecondaryButton("填充默认配色模板", FillDefaultColorTemplate);
            _btnFillDefaultTemplate.FontSize = 14;
            _btnFillDefaultTemplate.Padding = new Thickness(8, 3, 8, 3);
            _btnFillDefaultTemplate.HorizontalAlignment = HorizontalAlignment.Right;
            subHeader.Children.Add(_btnFillDefaultTemplate);

            Grid.SetRow(subHeader, 0);
            outer.Children.Add(subHeader);

            Grid subHost = new Grid();
            _skinSubColorPanel = BuildSkinColorEditorPanel();
            _skinSubStylePanel = BuildStyleLayoutPanel();
            subHost.Children.Add(_skinSubColorPanel);
            subHost.Children.Add(_skinSubStylePanel);

            Grid.SetRow(subHost, 1);
            outer.Children.Add(subHost);

            return CreateThemedCard(outer, new Thickness(12, 8, 12, 10), new Thickness(0));
        }

        private static Button CreateSubTabButton(string text, Action onClick)
        {
            Button btn = CreateRoleButton(text, "Tab", new Thickness(10, 4, 10, 4), onClick);
            btn.FontSize = 15;
            return btn;
        }

        private void SwitchSkinSubTab(int idx)
        {
            if (_skinSubColorPanel != null) _skinSubColorPanel.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed;
            if (_skinSubStylePanel != null) _skinSubStylePanel.Visibility = idx == 1 ? Visibility.Visible : Visibility.Collapsed;
            if (_btnFillDefaultTemplate != null) _btnFillDefaultTemplate.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed;

            StyleNavTab(_btnSubColorTab, idx == 0);
            StyleNavTab(_btnSubStyleTab, idx == 1);
        }

        private Grid BuildSkinColorEditorPanel()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Grid meta1 = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            meta1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
            meta1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            meta1.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            meta1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            meta1.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddFieldLabel(meta1, "皮肤 ID（英文/数字/_）", 0);
            AddFieldLabel(meta1, "显示名称", 2);

            _txtSkinId = CreateStyledTextBox("如 custom_skin_1", 0);
            _txtSkinId.TextChanged += delegate { OnSkinEditorChanged(false); };
            Grid.SetRow(_txtSkinId, 1); Grid.SetColumn(_txtSkinId, 0);
            meta1.Children.Add(_txtSkinId);

            _txtSkinName = CreateStyledTextBox("如 浅蓝紫简约", 0);
            _txtSkinName.TextChanged += delegate { OnSkinEditorChanged(false); };
            Grid.SetRow(_txtSkinName, 1); Grid.SetColumn(_txtSkinName, 2);
            meta1.Children.Add(_txtSkinName);

            Grid.SetRow(meta1, 0);
            g.Children.Add(meta1);

            Grid meta2 = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            meta2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
            meta2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            meta2.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            meta2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            meta2.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddFieldLabel(meta2, "颜色格式 (color_format)", 0);
            AddFieldLabel(meta2, "作者", 2);

            _cmbSkinFormat = new ComboBox
            {
                FontSize = 15.5,
                Padding = new Thickness(8, 4, 8, 4)
            };
            _cmbSkinFormat.Items.Add("rgba");
            _cmbSkinFormat.Items.Add("abgr");
            _cmbSkinFormat.Items.Add("argb");
            _cmbSkinFormat.SelectedIndex = 0;
            _cmbSkinFormat.SelectionChanged += delegate { OnSkinEditorChanged(true); };
            Grid.SetRow(_cmbSkinFormat, 1); Grid.SetColumn(_cmbSkinFormat, 0);
            meta2.Children.Add(_cmbSkinFormat);

            _txtSkinAuthor = CreateStyledTextBox("如 Custom", 0);
            _txtSkinAuthor.TextChanged += delegate { OnSkinEditorChanged(false); };
            Grid.SetRow(_txtSkinAuthor, 1); Grid.SetColumn(_txtSkinAuthor, 2);
            meta2.Children.Add(_txtSkinAuthor);

            Grid.SetRow(meta2, 1);
            g.Children.Add(meta2);

            _lblSkinPropsHint = new TextBlock
            {
                Text = "颜色参数（每行 键: 值，修改时上方实时预览）",
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(2, 0, 0, 4)
            };
            Grid.SetRow(_lblSkinPropsHint, 2);
            g.Children.Add(_lblSkinPropsHint);

            _txtSkinProps = new TextBox
            {
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalContentAlignment = VerticalAlignment.Top,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 14.5,
                Padding = new Thickness(8, 6, 8, 6)
            };
            _txtSkinProps.TextChanged += delegate { OnSkinEditorChanged(true); };
            Grid.SetRow(_txtSkinProps, 3);
            g.Children.Add(_txtSkinProps);

            StackPanel editBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 8, 0, 0)
            };
            Button btnCopyYaml = CreateSecondaryButton("复制 YAML", CopySelectedSkinYaml);
            btnCopyYaml.Margin = new Thickness(0, 0, 6, 0);
            Button btnSaveAsNew = CreateSecondaryButton("另存为新皮肤", SaveEditorAsNewSkin);
            btnSaveAsNew.Margin = new Thickness(0, 0, 6, 0);
            _btnSaveCurrentSkin = CreateSecondaryButton("保存当前皮肤修改", SaveEditorToSelectedSkin);

            editBtns.Children.Add(btnCopyYaml);
            editBtns.Children.Add(btnSaveAsNew);
            editBtns.Children.Add(_btnSaveCurrentSkin);
            Grid.SetRow(editBtns, 4);
            g.Children.Add(editBtns);
            return g;
        }

        private Button CreateSkinFilterChip(string label, string group, bool isFirst)
        {
            Button btn = CreateRoleButton(label, "Tab", new Thickness(9, 4, 9, 4), delegate
            {
                WeaselSkin prev = _editingSkin;
                if (_skinEditorDirty && prev != null && !prev.IsBuiltIn)
                {
                    if (!TryCommitEditorToSkin(prev, false)) return;
                    SetStatus("已自动暂存对「" + prev.DisplayName + "」的配色修改", Theme.Accent);
                }
                _skinFilterGroup = group;
                UpdateSkinFilterChips();
                if (_skinsView != null) _skinsView.Refresh();
                UpdateSkinEmptyState();
            });
            btn.Tag = group;
            btn.FontSize = 14.5;
            btn.Margin = isFirst ? new Thickness(0) : new Thickness(6, 0, 0, 0);
            _skinFilterChips.Add(btn);
            return btn;
        }

        private void UpdateSkinFilterChips()
        {
            int total = _skins.Count;
            int custom = 0;
            int builtIn = 0;
            foreach (WeaselSkin s in _skins)
            {
                if (s.IsBuiltIn) builtIn++;
                else custom++;
            }
            foreach (Button b in _skinFilterChips)
            {
                string tag = (string)b.Tag;
                if (tag == "ALL") b.Content = "全部 (" + total + ")";
                else if (tag == "CUSTOM") b.Content = "自定义 (" + custom + ")";
                else if (tag == "BUILTIN") b.Content = "小狼毫默认 (" + builtIn + ")";

                PageUi.SetSelected(b, tag == _skinFilterGroup);
            }
        }

        private static GroupStyle CreateSkinGroupStyle()
        {
            ControlTemplate tpl = new ControlTemplate(typeof(GroupItem));
            FrameworkElementFactory sp = new FrameworkElementFactory(typeof(StackPanel));

            FrameworkElementFactory hdr = new FrameworkElementFactory(typeof(Border));
            hdr.SetValue(Border.BackgroundProperty, Theme.BgMain);
            hdr.SetValue(Border.BorderBrushProperty, Theme.Divider);
            hdr.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
            hdr.SetValue(Border.PaddingProperty, new Thickness(10, 5, 10, 5));

            FrameworkElementFactory row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            FrameworkElementFactory lblName = new FrameworkElementFactory(typeof(TextBlock));
            lblName.SetBinding(TextBlock.TextProperty, new Binding("Name"));
            lblName.SetValue(TextBlock.FontSizeProperty, 14.0);
            lblName.SetValue(TextBlock.FontWeightProperty, FontWeights.SemiBold);
            lblName.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);

            Binding countBinding = new Binding("ItemCount");
            countBinding.StringFormat = " ({0})";
            FrameworkElementFactory lblCount = new FrameworkElementFactory(typeof(TextBlock));
            lblCount.SetBinding(TextBlock.TextProperty, countBinding);
            lblCount.SetValue(TextBlock.FontSizeProperty, 14.0);
            lblCount.SetValue(TextBlock.ForegroundProperty, Theme.TextMuted);

            row.AppendChild(lblName);
            row.AppendChild(lblCount);
            hdr.AppendChild(row);
            sp.AppendChild(hdr);

            FrameworkElementFactory items = new FrameworkElementFactory(typeof(ItemsPresenter));
            sp.AppendChild(items);

            tpl.VisualTree = sp;
            tpl.Seal();

            Style containerStyle = new Style(typeof(GroupItem));
            containerStyle.Setters.Add(new Setter(Control.TemplateProperty, tpl));

            GroupStyle gs = new GroupStyle();
            gs.ContainerStyle = containerStyle;
            return gs;
        }

        private int GetCustomInsertIndex()
        {
            for (int i = 0; i < _skins.Count; i++)
            {
                if (_skins[i].IsBuiltIn) return i;
            }
            return _skins.Count;
        }

        private string GenerateNextNewSkinId()
        {
            int idx = 1;
            while (true)
            {
                string candidate = "custom_skin_" + idx;
                bool exists = _skins.Any(delegate(WeaselSkin s) { return s.Id.Equals(candidate, StringComparison.OrdinalIgnoreCase); });
                if (!exists) return candidate;
                idx++;
            }
        }

        private void StartNewSkinDraft()
        {
            if (_skinEditorDirty && _editingSkin != null && !_editingSkin.IsBuiltIn)
            {
                if (!TryCommitEditorToSkin(_editingSkin, false)) return;
            }
            SwitchSkinSubTab(0);
            _isNewSkinDraft = true;
            _editingSkin = null;
            SelectSkinSilent(null);

            string newId = GenerateNextNewSkinId();
            string suffix = newId.Replace("custom_skin_", "");
            WeaselSkin draft = SkinStore.CreateDefaultSkinTemplate(newId, "我的新皮肤 " + suffix);

            _suppressSkinEditorEvents = true;
            _skinEditorDirty = false;
            _txtSkinId.Text = draft.Id;
            _txtSkinName.Text = draft.Name;
            _txtSkinAuthor.Text = draft.Author;
            _cmbSkinFormat.SelectedItem = "rgba";
            _txtSkinProps.Text = draft.FormatPropertiesText();
            _suppressSkinEditorEvents = false;

            UpdateSkinActionButtons();
            RenderSkinPreview(draft);
            _txtSkinName.Focus();
            _txtSkinName.SelectAll();
            SetStatus("已新建默认皮肤草稿，可调整配色后点「保存为新皮肤」或直接「应用此皮肤并部署」", Theme.Accent);
        }

        private void FillDefaultColorTemplate()
        {
            WeaselSkin sel = _skinGrid.SelectedItem as WeaselSkin;
            if (sel != null && sel.IsBuiltIn)
            {
                StartNewSkinDraft();
                return;
            }
            WeaselSkin tpl = SkinStore.CreateDefaultSkinTemplate(
                string.IsNullOrWhiteSpace(_txtSkinId.Text) ? GenerateNextNewSkinId() : _txtSkinId.Text.Trim(),
                string.IsNullOrWhiteSpace(_txtSkinName.Text) ? "新自定义皮肤" : _txtSkinName.Text.Trim());

            _suppressSkinEditorEvents = true;
            if (string.IsNullOrWhiteSpace(_txtSkinId.Text)) _txtSkinId.Text = tpl.Id;
            if (string.IsNullOrWhiteSpace(_txtSkinName.Text)) _txtSkinName.Text = tpl.Name;
            if (string.IsNullOrWhiteSpace(_txtSkinAuthor.Text)) _txtSkinAuthor.Text = tpl.Author;
            _cmbSkinFormat.SelectedItem = "rgba";
            _txtSkinProps.Text = tpl.FormatPropertiesText();
            _suppressSkinEditorEvents = false;

            if (sel != null && !sel.IsBuiltIn)
            {
                _skinEditorDirty = true;
            }
            else
            {
                _isNewSkinDraft = true;
                _skinEditorDirty = true;
            }
            UpdateSkinActionButtons();
            PreviewFromEditorInputs();
            SetStatus("已填充默认浅蓝紫配色模板，可按需微调颜色", Theme.Accent);
        }

        private void LoadSkinsData()
        {
            _isNewSkinDraft = false;
            _editingSkin = null;
            _skinEditorDirty = false;
            _styleSettings = WeaselStyleSettings.ParseFromYaml(_weaselFile.Text);
            _styleDirty = false;
            LoadStyleSettingsToUi();

            List<WeaselSkin> loaded = SkinStore.LoadFromWeaselCustom(_weaselFile.Text, out _activeLightSkin, out _activeDarkSkin);
            _skins = new ObservableCollection<WeaselSkin>(loaded);
            _skinsView = CollectionViewSource.GetDefaultView(_skins);
            _skinsView.GroupDescriptions.Clear();
            _skinsView.GroupDescriptions.Add(new PropertyGroupDescription("GroupName"));
            _skinsView.Filter = FilterSkin;
            _skinGrid.ItemsSource = _skinsView;
            RefreshActiveSkinBadges();
            UpdateSkinFilterChips();
            UpdateSkinEmptyState();

            WeaselSkin initial = PreferredVisibleSkin();
            SelectSkinSilent(initial);
            LoadSkinIntoEditor(initial);
        }

        private WeaselSkin PreferredVisibleSkin()
        {
            // The active skin may be hidden by the current search or group.
            var visible = _skinsView.Cast<WeaselSkin>();
            return visible.FirstOrDefault(s => s.IsActiveLight) ?? visible.FirstOrDefault();
        }

        private bool FilterSkin(object obj)
        {
            WeaselSkin s = obj as WeaselSkin;
            if (s == null) return false;
            if (_skinFilterGroup == "CUSTOM" && s.IsBuiltIn) return false;
            if (_skinFilterGroup == "BUILTIN" && !s.IsBuiltIn) return false;
            string q = _skinQuery;
            if (string.IsNullOrEmpty(q)) return true;
            return (s.Id != null && s.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                || (s.Name != null && s.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                || (s.Author != null && s.Author.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void RefreshActiveSkinBadges()
        {
            foreach (WeaselSkin s in _skins)
            {
                s.IsActiveLight = !string.IsNullOrEmpty(_activeLightSkin) && s.Id.Equals(_activeLightSkin, StringComparison.OrdinalIgnoreCase);
                s.IsActiveDark = !string.IsNullOrEmpty(_activeDarkSkin) && s.Id.Equals(_activeDarkSkin, StringComparison.OrdinalIgnoreCase);
            }
            if (_lblActiveSkins != null)
            {
                string lightTxt = string.IsNullOrWhiteSpace(_activeLightSkin) ? "未指定" : _activeLightSkin;
                string darkTxt = string.IsNullOrWhiteSpace(_activeDarkSkin) ? "未设置" : _activeDarkSkin;
                _lblActiveSkins.Text = string.Format("默认：{0}  |  深色：{1}", lightTxt, darkTxt);
            }
        }

        private string GetActiveLightSkinDisplayName()
        {
            if (string.IsNullOrWhiteSpace(_activeLightSkin)) return "未指定";
            WeaselSkin active = _skins.FirstOrDefault(delegate(WeaselSkin s)
            {
                return s.Id.Equals(_activeLightSkin, StringComparison.OrdinalIgnoreCase);
            });
            return active != null ? active.DisplayName : _activeLightSkin;
        }

        private void UpdateSkinActionButtons()
        {
            WeaselSkin sel = _skinGrid != null ? (_skinGrid.SelectedItem as WeaselSkin) : null;
            bool isBuiltIn = sel != null && sel.IsBuiltIn;
            bool hasTarget = sel != null || _isNewSkinDraft;

            if (_btnApplySkin != null)
            {
                _btnApplySkin.IsEnabled = hasTarget;
                if (sel != null && sel.IsActiveLight && !_isNewSkinDraft)
                {
                    _btnApplySkin.Content = _skinEditorDirty ? "保存并重新部署" : "当前已启用（重新部署）";
                }
                else
                {
                    _btnApplySkin.Content = "应用此皮肤并部署";
                }
            }
            if (_btnSetDarkSkin != null) _btnSetDarkSkin.IsEnabled = hasTarget;
            if (_btnClearDarkSkin != null) _btnClearDarkSkin.IsEnabled = true;
            if (_btnDeleteSkin != null) _btnDeleteSkin.IsEnabled = sel != null && !isBuiltIn;
            if (_btnSaveCurrentSkin != null)
            {
                _btnSaveCurrentSkin.IsEnabled = !isBuiltIn;
                _btnSaveCurrentSkin.Content = (sel == null) ? "保存为新皮肤" : "保存当前皮肤修改";
            }

            if (_lblPreviewBadge != null)
            {
                if (_isNewSkinDraft)
                {
                    _lblPreviewBadge.Text = "· 新建草稿（未启用）";
                    _lblPreviewBadge.Foreground = Theme.Accent;
                }
                else if (sel == null)
                {
                    _lblPreviewBadge.Text = "· 默认预览（空白）";
                    _lblPreviewBadge.Foreground = Theme.TextMuted;
                }
                else if (sel.IsActiveLight)
                {
                    _lblPreviewBadge.Text = isBuiltIn ? "· 当前已启用（内置）" : "· 当前已启用";
                    _lblPreviewBadge.Foreground = Theme.Success;
                }
                else if (sel.IsActiveDark)
                {
                    _lblPreviewBadge.Text = isBuiltIn ? "· 仅深色启用（内置）" : "· 仅深色启用";
                    _lblPreviewBadge.Foreground = Theme.Accent;
                }
                else
                {
                    _lblPreviewBadge.Text = isBuiltIn ? "· 仅预览（内置）" : "· 仅预览（未启用）";
                    _lblPreviewBadge.Foreground = Theme.Accent;
                }
            }

            if (_lblSkinPropsHint != null)
            {
                if (_isNewSkinDraft)
                {
                    _lblSkinPropsHint.Text = "新建皮肤草稿（已预填默认配色，调整后点击「保存为新皮肤」或直接「应用此皮肤并部署」）";
                }
                else if (sel == null)
                {
                    _lblSkinPropsHint.Text = "空白状态（上方展示默认预览；点击「＋ 新建皮肤」或「填充默认配色模板」即可快速创建）";
                }
                else if (isBuiltIn)
                {
                    _lblSkinPropsHint.Text = "小狼毫内置默认皮肤（只读引用，双击列表或点上方按钮即可切换；微调颜色后点「另存为新皮肤」存为自定义副本）";
                }
                else
                {
                    _lblSkinPropsHint.Text = "颜色参数（每行 键: 值，修改时上方实时预览；双击左侧皮肤行可直接切换）";
                }
            }
        }

        private void OnSkinEditorChanged(bool refreshPreview)
        {
            if (_suppressSkinEditorEvents) return;
            WeaselSkin sel = _skinGrid != null ? (_skinGrid.SelectedItem as WeaselSkin) : null;
            bool wasDirty = _skinEditorDirty;
            if (_isNewSkinDraft || (sel != null && !sel.IsBuiltIn))
            {
                _skinEditorDirty = true;
            }
            if (!wasDirty && _skinEditorDirty && sel != null && sel.IsActiveLight)
            {
                UpdateSkinActionButtons();
            }
            UpdateDirtyIndicators();
            if (refreshPreview) PreviewFromEditorInputs();
        }

        private void LoadSkinIntoEditor(WeaselSkin skin)
        {
            _editingSkin = skin;
            _suppressSkinEditorEvents = true;
            _skinEditorDirty = false;
            UpdateDirtyIndicators();
            if (skin == null)
            {
                _txtSkinId.Text = "";
                _txtSkinName.Text = "";
                _txtSkinAuthor.Text = "";
                _cmbSkinFormat.SelectedItem = "rgba";
                _txtSkinProps.Text = "";
            }
            else
            {
                _txtSkinId.Text = skin.Id ?? "";
                _txtSkinName.Text = skin.Name ?? "";
                _txtSkinAuthor.Text = skin.Author ?? "";
                string fmt = string.IsNullOrWhiteSpace(skin.ColorFormat) ? "abgr" : skin.ColorFormat.ToLowerInvariant();
                if (fmt != "rgba" && fmt != "argb" && fmt != "abgr") fmt = "abgr";
                _cmbSkinFormat.SelectedItem = fmt;
                _txtSkinProps.Text = skin.FormatPropertiesText();
            }
            _suppressSkinEditorEvents = false;

            UpdateSkinActionButtons();
            RenderSkinPreview(skin);
        }

        private void RenderCurrentPreview()
        {
            if (_isNewSkinDraft || _skinEditorDirty)
            {
                PreviewFromEditorInputs();
                return;
            }
            WeaselSkin sel = _skinGrid != null ? (_skinGrid.SelectedItem as WeaselSkin) : null;
            RenderSkinPreview(sel);
        }

        private void PreviewFromEditorInputs()
        {
            WeaselSkin temp = BuildSkinFromEditorInputs();
            if (temp != null && temp.Properties.Count > 0)
            {
                RenderSkinPreview(temp);
            }
            else
            {
                RenderSkinPreview(null);
            }
        }

        private WeaselSkin BuildSkinFromEditorInputs()
        {
            string id = (_txtSkinId.Text ?? "").Trim();
            string fmt = _cmbSkinFormat.SelectedItem as string;
            WeaselSkin skin = new WeaselSkin
            {
                Id = id,
                Name = (_txtSkinName.Text ?? "").Trim(),
                Author = (_txtSkinAuthor.Text ?? "").Trim(),
                ColorFormat = string.IsNullOrEmpty(fmt) ? "abgr" : fmt
            };
            skin.ReplacePropertiesFromText(_txtSkinProps.Text);
            return skin;
        }

        private WeaselSkin GetActiveEditableSkinSnapshot()
        {
            if (_isNewSkinDraft || _skinEditorDirty)
            {
                return BuildSkinFromEditorInputs();
            }
            return _skinGrid != null ? (_skinGrid.SelectedItem as WeaselSkin) : null;
        }

        private static double ClampDouble(double v, double min, double max)
        {
            return Math.Max(min, Math.Min(max, v));
        }

        private void RenderSkinPreview(WeaselSkin skin)
        {
            if (_pvCard == null) return;
            WeaselSkin effective = skin ?? _defaultPreviewSkin;
            _pvCard.Opacity = 1.0;

            Color back = effective.GetColor("back_color", Colors.White);
            Color border = effective.GetColor("border_color", back);
            Color text = effective.GetColor("candidate_text_color", effective.GetColor("text_color", Color.FromRgb(76, 79, 105)));
            Color label = effective.GetColor("label_color", text);
            Color preeditText = effective.GetColor("hilited_text_color", text);
            Color preeditBack = effective.GetColor("hilited_back_color", back);
            Color hiliteBack = effective.GetColor("hilited_candidate_back_color", effective.GetColor("hilited_back_color", Color.FromRgb(226, 230, 248)));
            Color hiliteBorder = effective.GetColor("hilited_candidate_border_color", hiliteBack);
            Color hiliteText = effective.GetColor("hilited_candidate_text_color", effective.GetColor("hilited_text_color", text));
            Color hiliteLabel = effective.GetColor("hilited_label_color",
                effective.GetColor("hilited_candidate_label_color", hiliteText));
            Color hiliteComment = effective.GetColor("hilited_comment_text_color",
                effective.GetColor("comment_text_color", hiliteLabel));

            Color markColor;
            bool hasMark = SkinStore.TryParseWeaselColor(effective.GetProp("hilited_mark_color"), effective.ColorFormat, out markColor)
                && markColor.A > 0;

            int shadowRad = _styleSettings != null ? _styleSettings.ShadowRadius : 5;
            if (shadowRad <= 0)
            {
                _pvShadow.Opacity = 0.0;
                _pvShadow.BlurRadius = 0;
            }
            else
            {
                _pvShadow.BlurRadius = ClampDouble(shadowRad * 2.0, 2, 28);
                Color shadow;
                if (SkinStore.TryParseWeaselColor(effective.GetProp("shadow_color"), effective.ColorFormat, out shadow) && shadow.A > 0)
                {
                    _pvShadow.Color = Color.FromRgb(shadow.R, shadow.G, shadow.B);
                    _pvShadow.Opacity = Math.Max(0.08, shadow.A / 255.0);
                }
                else
                {
                    _pvShadow.Color = Theme.ShadowColor;
                    _pvShadow.Opacity = 0.14;
                }
            }

            _pvBackBrush.Color = back;
            _pvBorderBrush.Color = border;
            _pvPreeditBackBrush.Color = preeditBack;
            _pvPreeditTextBrush.Color = preeditText;
            _pvHiliteBackBrush.Color = hiliteBack;
            _pvHiliteBorderBrush.Color = hiliteBorder;
            _pvMarkBar.Visibility = hasMark ? Visibility.Visible : Visibility.Collapsed;
            if (hasMark) _pvMarkBrush.Color = markColor;

            _pvHiliteLblBrush.Color = hiliteLabel;
            _pvHiliteTextBrush.Color = hiliteText;
            _pvHiliteCommentBrush.Color = hiliteComment;
            _pvCandLblBrush.Color = label;
            _pvCandTextBrush.Color = text;

            ApplyStyleToPreviewControls();
        }

        private bool PersistSkinsAndDeploy(string busyMsg)
        {
            if (RimePaths.IsDeploying)
            {
                SetStatus("正在部署中，请稍候再操作", Theme.Accent);
                return false;
            }
            try
            {
                _weaselFile.Save(FormatWeasel(_styleDirty, true));
                _skinsDirty = false;
                _styleDirty = false;
            }
            catch (Exception ex)
            {
                AppLog.Write("ManagerWindow.PersistSkinsAndDeploy", ex);
                SetStatus("写入 weasel.custom.yaml 失败：" + ex.Message, Theme.Danger);
                return false;
            }
            TriggerDeployAsync(busyMsg);
            return true;
        }

        private bool TryCommitPendingSkinChanges(bool includeUntouchedDraft)
        {
            if (_isNewSkinDraft && (includeUntouchedDraft || _skinEditorDirty))
            {
                WeaselSkin created;
                return TrySaveEditorAsNewSkin(out created);
            }
            if (_skinEditorDirty)
            {
                WeaselSkin target = _editingSkin ?? (_skinGrid != null ? (_skinGrid.SelectedItem as WeaselSkin) : null);
                if (target != null && !target.IsBuiltIn)
                {
                    return TryCommitEditorToSkin(target, true);
                }
                _skinEditorDirty = false;
            }
            return true;
        }

        private void ApplyActiveSkinChange(bool dark, bool clearDark)
        {
            if (RimePaths.IsDeploying)
            {
                SetStatus("正在部署中，请稍候再操作", Theme.Accent);
                return;
            }
            WeaselSkin sel = null;
            if (clearDark)
            {
                if (string.IsNullOrWhiteSpace(_activeDarkSkin))
                {
                    SetStatus("当前未设置独立深色模式皮肤", Theme.TextMuted);
                    return;
                }
            }
            else
            {
                sel = _skinGrid.SelectedItem as WeaselSkin;
                if (sel == null && _isNewSkinDraft && !TrySaveEditorAsNewSkin(out sel)) return;
                if (sel == null)
                {
                    SetStatus(dark ? "请先在左侧选择一套深色皮肤" : "请先在左侧选择一套皮肤，或点击「＋ 新建皮肤」", Theme.Danger);
                    return;
                }
                if (_skinEditorDirty && !sel.IsBuiltIn && !TryCommitEditorToSkin(sel, true)) return;
            }

            string prev = dark ? _activeDarkSkin : _activeLightSkin;
            string nextId = clearDark ? null : sel.Id;
            if (dark) _activeDarkSkin = nextId;
            else _activeLightSkin = nextId;
            RefreshActiveSkinBadges();
            UpdateSkinActionButtons();

            string msg = clearDark
                ? "已取消深色模式皮肤（始终使用默认皮肤），正在重新部署..."
                : (dark ? "已设深色模式皮肤为「" : "已切换启用皮肤为「") + sel.DisplayName + "」，正在重新部署...";
            if (!PersistSkinsAndDeploy(msg))
            {
                if (dark) _activeDarkSkin = prev;
                else _activeLightSkin = prev;
                RefreshActiveSkinBadges();
                UpdateSkinActionButtons();
            }
        }

        private void ApplySelectedSkinAsLight() { ApplyActiveSkinChange(false, false); }
        private void ApplySelectedSkinAsDark() { ApplyActiveSkinChange(true, false); }
        private void ClearDarkSkin() { ApplyActiveSkinChange(true, true); }

        private bool TryCommitEditorToSkin(WeaselSkin target, bool refreshPreview)
        {
            if (target == null || target.IsBuiltIn)
            {
                _skinEditorDirty = false;
                return false;
            }
            WeaselSkin edited = BuildSkinFromEditorInputs();
            if (!SkinStore.IsValidSkinId(edited.Id))
            {
                SetStatus("皮肤 ID 只能包含英文字母、数字、下划线和连字符（例如 latte_minimal）", Theme.Danger);
                return false;
            }
            bool dup = _skins.Any(delegate(WeaselSkin s)
            {
                return !ReferenceEquals(s, target) && s.Id.Equals(edited.Id, StringComparison.OrdinalIgnoreCase);
            });
            if (dup)
            {
                SetStatus("已存在同名皮肤 ID「" + edited.Id + "」，请更换 ID 或点击「另存为新皮肤」", Theme.Danger);
                return false;
            }

            string oldId = target.Id;
            target.Id = edited.Id;
            target.Name = edited.Name;
            target.Author = edited.Author;
            target.ColorFormat = edited.ColorFormat;
            target.Properties.Clear();
            foreach (KeyValuePair<string, string> kv in edited.Properties)
            {
                target.Properties.Add(kv);
            }
            target.NotifyColorsChanged();

            if (!string.IsNullOrEmpty(_activeLightSkin) && _activeLightSkin.Equals(oldId, StringComparison.OrdinalIgnoreCase))
            {
                _activeLightSkin = target.Id;
            }
            if (!string.IsNullOrEmpty(_activeDarkSkin) && _activeDarkSkin.Equals(oldId, StringComparison.OrdinalIgnoreCase))
            {
                _activeDarkSkin = target.Id;
            }
            _skinsDirty = true;
            _skinEditorDirty = false;
            RefreshActiveSkinBadges();
            _skinsView.Refresh();
            if (refreshPreview) RenderSkinPreview(target);
            return true;
        }

        private void SaveEditorToSelectedSkin()
        {
            WeaselSkin sel = _skinGrid.SelectedItem as WeaselSkin;
            if (sel == null)
            {
                SaveEditorAsNewSkin();
                return;
            }
            if (sel.IsBuiltIn)
            {
                SetStatus("内置默认皮肤为只读引用，请点击「另存为新皮肤」保存为自定义副本", Theme.Accent);
                return;
            }
            if (!TryCommitEditorToSkin(sel, true)) return;
            SetStatus("已保存皮肤「" + sel.DisplayName + "」的修改（点击右下角「保存并重新部署」生效）", Theme.Accent);
        }

        private string GenerateUniqueCustomSkinId(string baseId)
        {
            string candidate = baseId + "_custom";
            int n = 2;
            while (_skins.Any(delegate(WeaselSkin s) { return s.Id.Equals(candidate, StringComparison.OrdinalIgnoreCase); }))
            {
                candidate = baseId + "_custom_" + n;
                n++;
            }
            return candidate;
        }

        private bool TrySaveEditorAsNewSkin(out WeaselSkin created)
        {
            created = BuildSkinFromEditorInputs();
            if (!SkinStore.IsValidSkinId(created.Id))
            {
                SetStatus("请先填写合法的新皮肤 ID（英文字母、数字、_ 或 -）", Theme.Danger);
                created = null;
                return false;
            }
            string createdId = created.Id;
            WeaselSkin conflict = _skins.FirstOrDefault(delegate(WeaselSkin s)
            {
                return s.Id.Equals(createdId, StringComparison.OrdinalIgnoreCase);
            });
            bool autoRenamed = false;
            if (conflict != null)
            {
                if (conflict.IsBuiltIn)
                {
                    created.Id = GenerateUniqueCustomSkinId(created.Id);
                    autoRenamed = true;
                }
                else
                {
                    SetStatus("皮肤 ID「" + created.Id + "」已存在，请换一个新的 ID", Theme.Danger);
                    created = null;
                    return false;
                }
            }
            if (created.Properties.Count == 0)
            {
                SetStatus("颜色参数不能为空（可点右上角「填充默认配色模板」）", Theme.Danger);
                created = null;
                return false;
            }

            created.IsBuiltIn = false;
            _isNewSkinDraft = false;
            _skinEditorDirty = false;
            _skins.Insert(GetCustomInsertIndex(), created);
            if (_skinFilterGroup == "BUILTIN") _skinFilterGroup = "CUSTOM";
            ClearSkinSearchSilent();
            RefreshSkinList(created, true);
            _skinsDirty = true;
            SetStatus(autoRenamed
                ? ("已基于默认皮肤另存为自定义副本「" + created.DisplayName + " (" + created.Id + ")」（双击或点「应用此皮肤并部署」立即启用）")
                : ("已保存新皮肤「" + created.DisplayName + "」（双击或点「应用此皮肤并部署」立即启用）"),
                Theme.Accent);
            return true;
        }

        private void SaveEditorAsNewSkin()
        {
            WeaselSkin created;
            TrySaveEditorAsNewSkin(out created);
        }

        private void DeleteSelectedSkin()
        {
            WeaselSkin sel = _skinGrid.SelectedItem as WeaselSkin;
            if (sel == null)
            {
                SetStatus("请先选择要删除的皮肤", Theme.Danger);
                return;
            }
            if (sel.IsBuiltIn)
            {
                SetStatus("小狼毫内置默认皮肤不可删除，仅支持删除自定义皮肤", Theme.Danger);
                return;
            }
            if (sel.IsActiveLight)
            {
                SetStatus("皮肤「" + sel.DisplayName + "」正在作为默认皮肤使用，请先切换到其他皮肤后再删除", Theme.Danger);
                return;
            }

            MessageBoxResult confirm = MessageBox.Show(
                this,
                "确定要删除自定义皮肤「" + sel.DisplayName + " (" + sel.Id + ")」吗？",
                "删除皮肤",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (confirm != MessageBoxResult.Yes) return;

            if (sel.IsActiveDark)
            {
                _activeDarkSkin = null;
            }
            _skinEditorDirty = false;
            _editingSkin = null;
            _skins.Remove(sel);
            WeaselSkin shadowedBuiltIn = SkinStore.LoadBuiltInSkins()
                .Find(b => b.Id.Equals(sel.Id, StringComparison.OrdinalIgnoreCase));
            if (shadowedBuiltIn != null) _skins.Add(shadowedBuiltIn);
            _skinsDirty = true;
            WeaselSkin next = _skins.FirstOrDefault(s => !s.IsBuiltIn && FilterSkin(s))
                ?? _skins.FirstOrDefault(FilterSkin);
            RefreshSkinList(next, true);
            SetStatus("已删除皮肤「" + sel.DisplayName + "」（点击右下角「保存并重新部署」写入配置）", Theme.Accent);
        }

        private void MergeImportedSkins(List<WeaselSkin> imported, string sourceLabel)
        {
            if (imported == null || imported.Count == 0)
            {
                SetStatus("未在" + sourceLabel + "中解析到有效的皮肤配色（请确认包含 back_color 等颜色字段）", Theme.Danger);
                return;
            }

            int added = 0;
            int updated = 0;
            WeaselSkin lastSkin = null;
            foreach (WeaselSkin item in imported)
            {
                item.IsBuiltIn = false;
                WeaselSkin existing = _skins.FirstOrDefault(delegate(WeaselSkin s)
                {
                    return s.Id.Equals(item.Id, StringComparison.OrdinalIgnoreCase);
                });
                if (existing != null && !existing.IsBuiltIn)
                {
                    existing.Name = item.Name;
                    existing.Author = item.Author;
                    existing.ColorFormat = item.ColorFormat;
                    existing.Properties.Clear();
                    foreach (KeyValuePair<string, string> kv in item.Properties) existing.Properties.Add(kv);
                    existing.NotifyColorsChanged();
                    updated++;
                    lastSkin = existing;
                }
                else
                {
                    if (existing != null && existing.IsBuiltIn)
                    {
                        _skins.Remove(existing);
                        updated++;
                    }
                    else
                    {
                        added++;
                    }
                    _skins.Insert(GetCustomInsertIndex(), item);
                    lastSkin = item;
                }
            }

            _isNewSkinDraft = false;
            _skinEditorDirty = false;
            _editingSkin = null;
            if (_skinFilterGroup == "BUILTIN") _skinFilterGroup = "CUSTOM";
            ClearSkinSearchSilent();
            RefreshSkinList(lastSkin, lastSkin != null);
            _skinsDirty = true;
            SetStatus(string.Format("✓ 已从{0}导入皮肤：新增 {1} 套、更新 {2} 套（双击或点「应用此皮肤并部署」立即启用）",
                sourceLabel, added, updated), Theme.Success);
        }

        private void ImportSkinsFromFile()
        {
            OpenFileDialog dlg = new OpenFileDialog
            {
                Title = "选择小狼毫皮肤 YAML 文件（支持单套或多套配色文件）",
                Filter = "YAML 皮肤文件 (*.yaml;*.yml;*.txt)|*.yaml;*.yml;*.txt|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                string content = File.ReadAllText(dlg.FileName, RimePaths.Utf8NoBom);
                string fallbackId = Path.GetFileNameWithoutExtension(dlg.FileName);
                fallbackId = System.Text.RegularExpressions.Regex.Replace(fallbackId ?? "imported_skin", "[^A-Za-z0-9_-]", "_");
                List<WeaselSkin> parsed = SkinStore.ParseSkinsFromYaml(content, fallbackId);
                MergeImportedSkins(parsed, "文件");
            }
            catch (Exception ex)
            {
                AppLog.Write("ManagerWindow.ImportSkinsFromFile", ex);
                SetStatus("导入文件失败：" + ex.Message, Theme.Danger);
            }
        }

        private void ImportSkinsFromPaste()
        {
            Grid content = new Grid();
            content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            TextBlock hint = new TextBlock
            {
                Text = "支持直接粘贴 GitHub 主题仓库（如 rime-color-scheme 的 xxd.weasel.yaml）、RimeSeeMe 导出片段或单套配色 YAML（可一次粘贴多套皮肤）：",
                FontSize = 15,
                Foreground = Theme.TextMuted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8)
            };
            Grid.SetRow(hint, 0);
            content.Children.Add(hint);

            TextBox box = new TextBox
            {
                AcceptsReturn = true,
                AcceptsTab = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalContentAlignment = VerticalAlignment.Top,
                FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                FontSize = 14.5,
                Padding = new Thickness(8)
            };
            Grid.SetRow(box, 1);
            content.Children.Add(box);

            TextBlock warn = new TextBlock
            {
                Text = "",
                FontSize = 14.5,
                Foreground = Theme.Danger,
                VerticalAlignment = VerticalAlignment.Center
            };
            box.TextChanged += delegate { if (!string.IsNullOrEmpty(warn.Text)) warn.Text = ""; };
            box.Loaded += delegate { box.Focus(); };

            if (!ShowModalDialog("粘贴 YAML 导入皮肤", content, "解析并导入", delegate
            {
                if (!string.IsNullOrWhiteSpace(box.Text)) return true;
                warn.Text = "请先粘贴皮肤 YAML 内容";
                box.Focus();
                return false;
            }, 560, 420, true, warn)) return;

            List<WeaselSkin> parsed = SkinStore.ParseSkinsFromYaml(box.Text, "pasted_skin_" + (_skins.Count + 1));
            MergeImportedSkins(parsed, "剪贴板 YAML");
        }

        private void ExportSelectedSkin()
        {
            WeaselSkin snap = GetActiveEditableSkinSnapshot();
            if (snap == null || !SkinStore.IsValidSkinId(snap.Id))
            {
                SetStatus("请先选择一套皮肤，或在新建草稿中填写合法的皮肤 ID", Theme.Danger);
                return;
            }
            SaveFileDialog dlg = new SaveFileDialog
            {
                Title = "导出选中皮肤",
                FileName = snap.Id + ".yaml",
                Filter = "YAML 皮肤文件 (*.yaml)|*.yaml|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                AtomicFile.WriteUtf8NoBom(dlg.FileName, SkinStore.ExportSkinsToYaml(new WeaselSkin[] { snap }));
                SetStatus("✓ 已导出皮肤到 " + dlg.FileName, Theme.Success);
            }
            catch (Exception ex)
            {
                SetStatus("导出失败：" + ex.Message, Theme.Danger);
            }
        }

        private void ExportAllSkins()
        {
            WeaselSkin dirtyEdit = null;
            if (_skinEditorDirty && _editingSkin != null && !_editingSkin.IsBuiltIn)
            {
                WeaselSkin snap = BuildSkinFromEditorInputs();
                if (!SkinStore.IsValidSkinId(snap.Id))
                {
                    SetStatus("当前正在编辑的皮肤 ID 不合法，请修正后再导出全部", Theme.Danger);
                    return;
                }
                bool dupId = _skins.Any(delegate(WeaselSkin s)
                {
                    return !ReferenceEquals(s, _editingSkin) && !s.IsBuiltIn
                        && s.Id.Equals(snap.Id, StringComparison.OrdinalIgnoreCase);
                });
                if (dupId)
                {
                    SetStatus("当前正在编辑的皮肤 ID「" + snap.Id + "」与其他自定义皮肤重复，请修正后再导出全部", Theme.Danger);
                    return;
                }
                dirtyEdit = snap;
            }

            List<WeaselSkin> customSkins = new List<WeaselSkin>();
            foreach (WeaselSkin s in _skins)
            {
                if (s.IsBuiltIn) continue;
                customSkins.Add((dirtyEdit != null && ReferenceEquals(s, _editingSkin)) ? dirtyEdit : s);
            }
            if (_isNewSkinDraft && _skinEditorDirty)
            {
                WeaselSkin draft = BuildSkinFromEditorInputs();
                if (SkinStore.IsValidSkinId(draft.Id) && draft.Properties.Count > 0
                    && !customSkins.Any(delegate(WeaselSkin s) { return s.Id.Equals(draft.Id, StringComparison.OrdinalIgnoreCase); }))
                {
                    customSkins.Add(draft);
                }
            }
            if (customSkins.Count == 0)
            {
                SetStatus("当前没有可导出的自定义皮肤", Theme.Danger);
                return;
            }
            SaveFileDialog dlg = new SaveFileDialog
            {
                Title = "导出全部自定义皮肤",
                FileName = "weasel_skins_backup.yaml",
                Filter = "YAML 皮肤文件 (*.yaml)|*.yaml|所有文件 (*.*)|*.*"
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                AtomicFile.WriteUtf8NoBom(dlg.FileName, SkinStore.ExportSkinsToYaml(customSkins));
                SetStatus(string.Format("✓ 已导出全部 {0} 套自定义皮肤到 {1}", customSkins.Count, dlg.FileName), Theme.Success);
            }
            catch (Exception ex)
            {
                SetStatus("导出失败：" + ex.Message, Theme.Danger);
            }
        }

        private void CopySelectedSkinYaml()
        {
            WeaselSkin snap = GetActiveEditableSkinSnapshot();
            if (snap == null || !SkinStore.IsValidSkinId(snap.Id))
            {
                SetStatus("请先选择一套皮肤或填写合法的皮肤 ID", Theme.Danger);
                return;
            }
            try
            {
                Clipboard.SetText(SkinStore.ExportSkinsToYaml(new WeaselSkin[] { snap }));
                SetStatus("✓ 已复制皮肤「" + snap.DisplayName + "」的 YAML 到剪贴板", Theme.Success);
            }
            catch (Exception ex)
            {
                SetStatus("复制失败：" + ex.Message, Theme.Danger);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace RimeBar
{
    public partial class ManagerWindow
    {
        private ComboBox _groupFilter, _editGroup;
        private Button _renameGroup, _removeGroup;
        private TextBlock _phraseCount;
        private DockPanel _phraseTools;
        private Button _commitPhrase, _resetPhrase, _deletePhrase, _earlier, _later;
        private TextBox _activeRowPosBox;
        private bool _loadingPhrase, _phrasePending, _committingRowPos;
        private List<PhraseItem> _peers = new List<PhraseItem>();
        private PhraseItem SelectedPhrase { get { return _phraseGrid.SelectedItem as PhraseItem; } }
        private string _phraseQuery = "";

        private static ComboBox PhraseCombo(int width)
        {
            return new ComboBox { Width = width, FontSize = 15.5, VerticalContentAlignment = VerticalAlignment.Center,
                Padding = new Thickness(6, 5, 6, 5), MinHeight = 34 };
        }

        private Grid BuildPhrasesTab()
        {
            Grid panel = new Grid();
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            panel.RowDefinitions.Add(new RowDefinition());
            panel.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _phraseTools = top;
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            DockPanel.SetDock(actions, Dock.Right);
            _renameGroup = CreateSecondaryButton("重命名", delegate { EditGroup(true); });
            _removeGroup = CreateDangerButton("删除组", RemoveGroup);
            foreach (Button button in new[] { CreateSecondaryButton("新建组", delegate { EditGroup(false); }),
                _renameGroup, _removeGroup, CreateSecondaryButton("导入…", ImportPhrases), CreatePrimaryButton("导出…", ExportPhrases) })
            {
                button.Margin = new Thickness(6, 0, 0, 0);
                actions.Children.Add(button);
            }
            top.Children.Add(actions);
            _groupFilter = PhraseCombo(160);
            _groupFilter.ToolTip = "按分组筛选";
            _groupFilter.SelectionChanged += delegate
            {
                if (_groupFilter.SelectedItem == null) return;
                _phraseCategory = (string)_groupFilter.SelectedItem;
                _renameGroup.IsEnabled = _removeGroup.IsEnabled = _phraseCategory != PhraseBook.All && !PhraseBook.BuiltIn.Contains(_phraseCategory);
                ResetPhraseEditor();
                FilterRows();
            };
            top.Children.Add(_groupFilter);
            _txtPhraseSearch = CreateStyledTextBox("搜索编码或上屏内容", 0);
            _txtPhraseSearch.Margin = new Thickness(8, 0, 2, 0);
            _txtPhraseSearch.TextChanged += delegate
            {
                _phraseQuery = _txtPhraseSearch.Text.Trim();
                FilterRows();
            };
            top.Children.Add(_txtPhraseSearch);
            panel.Children.Add(top);

            _phraseGrid = CreateStyledDataGrid();
            _phraseGrid.IsSynchronizedWithCurrentItem = false;
            _phraseGrid.CanUserSortColumns = false;
            _phraseGrid.Columns.Add(CreateTextColumn("分组", "Group", new DataGridLength(150)));
            _phraseGrid.Columns.Add(CreateTextColumn("触发编码", "Code", new DataGridLength(125)));
            _phraseGrid.Columns.Add(CreateTextColumn("上屏内容", "Text", new DataGridLength(1, DataGridLengthUnitType.Star)));
            _phraseGrid.Columns.Add(CreatePositionColumn());
            _phraseGrid.SelectionChanged += delegate { LoadPhraseEditor(); };
            _phraseGrid.ToolTip = "↑↓ 选择词条，可直接在候选位置列点箭头或输入数字调整，Ctrl + ↑↓ 移动，Delete 删除";
            _phraseGrid.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.OriginalSource is TextBoxBase) return;
                if (SelectedPhrase == null) return;
                if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.Up || e.Key == Key.Down))
                {
                    e.Handled = true;
                    var item = SelectedPhrase;
                    int position = item.Position + (e.Key == Key.Up ? -1 : 1);
                    int max = _book.MaxPositionFor(item.Code, item);
                    if (position < 1 || position > max)
                    {
                        SetStatus("候选位置范围为 1 至 " + max, Theme.TextMuted);
                        return;
                    }
                    if (CommitPhrase(position)) FocusPhraseRow(item);
                }
                else if (Keyboard.Modifiers == ModifierKeys.None && e.Key == Key.Delete)
                {
                    e.Handled = true;
                    if (!e.IsRepeat) DeleteSelectedPhrase();
                }
            };
            var list = CreateThemedWell(_phraseGrid);
            Grid.SetRow(list, 1);
            panel.Children.Add(list);

            Grid editor = new Grid { Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 0; i < 3; i++) editor.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            foreach (int width in new[] { 165, 125, 0, 168 })
                editor.ColumnDefinitions.Add(new ColumnDefinition { Width = width == 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(width) });
            _editGroup = PhraseCombo(157);
            _editGroup.HorizontalAlignment = HorizontalAlignment.Left;
            _txtCode = CreateStyledTextBox("如 gi", 0);
            _txtContent = CreateStyledTextBox("输入上屏内容", 0);
            _txtPosition = CreateStyledTextBox("默认 1", 0);
            _txtPosition.ToolTip = "默认第 1 位（已有同编码词时排末位）。↑ 提前，↓ 后移，可调 1–99，前留空位给默认拼音候选。";
            _earlier = CreateRoleButton("↑", "Secondary", new Thickness(7, 3, 7, 3), delegate { StepPosition(-1); });
            _later = CreateRoleButton("↓", "Secondary", new Thickness(7, 3, 7, 3), delegate { StepPosition(1); });
            _earlier.ToolTip = "提前一位";
            _later.ToolTip = "后移一位";
            var spinner = new DockPanel();
            foreach (Button arrow in new[] { _later, _earlier })
            {
                arrow.Margin = new Thickness(4, 0, 0, 0);
                DockPanel.SetDock(arrow, Dock.Right);
                spinner.Children.Add(arrow);
            }
            spinner.Children.Add(_txtPosition);
            _txtCode.TextChanged += delegate
            {
                if (_loadingPhrase) return;
                string code = _txtCode.Text.Trim();
                var item = SelectedPhrase;
                _peers = _book.Peers(code, item);
                if (item != null)
                    _txtPosition.Text = code == item.Code ? item.Position.ToString(CultureInfo.InvariantCulture) : "";
                else if (code.Length == 0)
                    _txtPosition.Text = "";
                UpdatePhraseEditor();
            };
            _txtContent.TextChanged += delegate { UpdatePhraseEditor(); };
            _txtPosition.TextChanged += delegate { UpdatePhraseEditor(); };
            _editGroup.SelectionChanged += delegate { UpdatePhraseEditor(); };
            _editGroup.PreviewKeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (_editGroup.IsDropDownOpen || Keyboard.Modifiers != ModifierKeys.None) return;
                if (e.Key == Key.Enter)
                {
                    if (!e.IsRepeat && _phrasePending) CommitPhrase();
                    e.Handled = true;
                }
                else if (e.Key == Key.Escape && _phrasePending)
                {
                    CancelPhraseEdit();
                    e.Handled = true;
                }
            };
            foreach (var input in new[] { _txtCode, _txtContent, _txtPosition })
                input.PreviewKeyDown += PhraseKeyDown;
            string[] labels = { "所属分组", "触发编码", "上屏内容", "候选位置" };
            FrameworkElement[] inputs = { _editGroup, _txtCode, _txtContent, spinner };
            for (int i = 0; i < inputs.Length; i++)
            {
                AddFieldLabel(editor, labels[i], i);
                if (i == 1 || i == 2) inputs[i].Margin = new Thickness(0, 0, 8, 0);
                Grid.SetColumn(inputs[i], i);
                Grid.SetRow(inputs[i], 1);
                editor.Children.Add(inputs[i]);
            }
            var footer = new DockPanel { Margin = new Thickness(0, 9, 0, 0) };
            var edits = new StackPanel { Orientation = Orientation.Horizontal };
            _resetPhrase = CreateSecondaryButton("新建", delegate
            {
                if (_phrasePending) CancelPhraseEdit();
                else ResetPhraseEditor();
                _txtCode.Focus();
            });
            _deletePhrase = CreateDangerButton("删除", DeleteSelectedPhrase);
            _commitPhrase = CreatePrimaryButton("添加", delegate { CommitPhrase(); });
            foreach (var button in new[] { _resetPhrase, _deletePhrase, _commitPhrase })
            {
                button.Margin = new Thickness(6, 0, 0, 0);
                edits.Children.Add(button);
            }
            DockPanel.SetDock(edits, Dock.Right);
            footer.Children.Add(edits);
            _phraseCount = new TextBlock { Foreground = Theme.TextMuted, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
            footer.Children.Add(_phraseCount);
            Grid.SetRow(footer, 2);
            Grid.SetColumnSpan(footer, 4);
            editor.Children.Add(footer);
            Grid.SetRow(editor, 2);
            panel.Children.Add(editor);
            return panel;
        }

        private DataGridTemplateColumn CreatePositionColumn()
        {
            var stack = new FrameworkElementFactory(typeof(StackPanel));
            stack.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
            stack.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            stack.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            stack.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 2, 4, 2));

            var up = new FrameworkElementFactory(typeof(Button));
            up.SetValue(ContentControl.ContentProperty, "↑");
            up.SetValue(PageUi.RoleProperty, "StepLeft");
            up.SetResourceReference(FrameworkElement.StyleProperty, "PageButtonStyle");
            up.SetValue(FrameworkElement.WidthProperty, 28.0);
            up.SetValue(FrameworkElement.HeightProperty, 28.0);
            up.SetValue(Control.PaddingProperty, new Thickness(0));
            up.SetValue(Control.FontSizeProperty, 14.0);
            up.SetValue(UIElement.FocusableProperty, false);
            up.SetValue(FrameworkElement.ToolTipProperty, "提前一位");
            up.SetBinding(UIElement.IsEnabledProperty, new Binding("CanMoveEarlier"));
            up.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnRowPositionEarlier));

            var box = new FrameworkElementFactory(typeof(TextBox));
            box.SetValue(PageUi.FlatCornersProperty, true);
            box.SetValue(FrameworkElement.WidthProperty, 44.0);
            box.SetValue(FrameworkElement.HeightProperty, 28.0);
            box.SetValue(Control.FontSizeProperty, 15.0);
            box.SetValue(Control.PaddingProperty, new Thickness(2, 0, 2, 0));
            box.SetValue(Control.HorizontalContentAlignmentProperty, HorizontalAlignment.Center);
            box.SetValue(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center);
            box.SetValue(FrameworkElement.ToolTipProperty, "直接输入候选位置（1–99），Enter 确认，↑↓ 调整");
            box.SetBinding(TextBox.TextProperty, new Binding("Position") { Mode = BindingMode.OneWay });
            box.AddHandler(UIElement.PreviewMouseLeftButtonDownEvent, new MouseButtonEventHandler(OnRowPositionMouseDown));
            box.AddHandler(UIElement.GotKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnRowPositionGotFocus));
            box.AddHandler(UIElement.LostKeyboardFocusEvent, new KeyboardFocusChangedEventHandler(OnRowPositionLostFocus));
            box.AddHandler(UIElement.PreviewKeyDownEvent, new KeyEventHandler(OnRowPositionKeyDown));
            box.AddHandler(TextBoxBase.TextChangedEvent, new TextChangedEventHandler(OnRowPositionTextChanged));

            var down = new FrameworkElementFactory(typeof(Button));
            down.SetValue(ContentControl.ContentProperty, "↓");
            down.SetValue(PageUi.RoleProperty, "StepRight");
            down.SetResourceReference(FrameworkElement.StyleProperty, "PageButtonStyle");
            down.SetValue(FrameworkElement.WidthProperty, 28.0);
            down.SetValue(FrameworkElement.HeightProperty, 28.0);
            down.SetValue(Control.PaddingProperty, new Thickness(0));
            down.SetValue(Control.FontSizeProperty, 14.0);
            down.SetValue(UIElement.FocusableProperty, false);
            down.SetValue(FrameworkElement.ToolTipProperty, "后移一位");
            down.AddHandler(Button.ClickEvent, new RoutedEventHandler(OnRowPositionLater));

            stack.AppendChild(up);
            stack.AppendChild(box);
            stack.AppendChild(down);

            return new DataGridTemplateColumn
            {
                Header = "候选位置",
                Width = new DataGridLength(132),
                CellTemplate = new DataTemplate { VisualTree = stack }
            };
        }

        private void OnRowPositionMouseDown(object sender, MouseButtonEventArgs e)
        {
            var tb = sender as TextBox;
            if (tb != null && !tb.IsKeyboardFocusWithin)
            {
                e.Handled = true;
                tb.Focus();
            }
        }

        private void OnRowPositionTextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateDirtyIndicators();
        }

        private bool HasPendingRowPositionEdit()
        {
            if (_activeRowPosBox == null || !_activeRowPosBox.IsKeyboardFocused || _book == null) return false;
            var item = _activeRowPosBox.DataContext as PhraseItem;
            return item != null && _book.Items.Contains(item) &&
                _activeRowPosBox.Text.Trim() != item.Position.ToString(CultureInfo.InvariantCulture);
        }

        private void OnRowPositionGotFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            var tb = sender as TextBox;
            _activeRowPosBox = tb;
            var item = tb != null ? tb.DataContext as PhraseItem : null;
            if (item != null && SelectedPhrase != item && !_phrasePending) _phraseGrid.SelectedItem = item;
            if (tb != null) tb.SelectAll();
        }

        private void OnRowPositionLostFocus(object sender, KeyboardFocusChangedEventArgs e)
        {
            var tb = sender as TextBox;
            if (ReferenceEquals(_activeRowPosBox, tb)) _activeRowPosBox = null;
            if (_committingRowPos || _loadingPhrase) return;
            var item = tb != null ? tb.DataContext as PhraseItem : null;
            if (tb == null || item == null || _book == null || !_book.Items.Contains(item)) return;
            if (tb.Text.Trim() != item.Position.ToString(CultureInfo.InvariantCulture))
                CommitRowPosition(item, tb, false);
        }

        private void OnRowPositionKeyDown(object sender, KeyEventArgs e)
        {
            var tb = sender as TextBox;
            var item = tb != null ? tb.DataContext as PhraseItem : null;
            if (tb == null || item == null || Keyboard.Modifiers != ModifierKeys.None) return;
            if (e.Key == Key.Up || e.Key == Key.Down)
            {
                e.Handled = true;
                StepRowPosition(item, e.Key == Key.Up ? -1 : 1, true);
            }
            else if (e.Key == Key.Enter)
            {
                e.Handled = true;
                if (!e.IsRepeat) CommitRowPosition(item, tb, true);
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                tb.Text = item.Position.ToString(CultureInfo.InvariantCulture);
                FocusPhraseRow(item);
            }
        }

        private void OnRowPositionEarlier(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var item = ((FrameworkElement)sender).DataContext as PhraseItem;
            if (item != null && !_phrasePending) StepRowPosition(item, -1, false);
        }

        private void OnRowPositionLater(object sender, RoutedEventArgs e)
        {
            e.Handled = true;
            var item = ((FrameworkElement)sender).DataContext as PhraseItem;
            if (item != null && !_phrasePending) StepRowPosition(item, 1, false);
        }

        private void FocusRowPositionBox(PhraseItem select)
        {
            if (select == null || _phraseGrid == null) return;
            _phraseGrid.ScrollIntoView(select, _phraseGrid.Columns[3]);
            _phraseGrid.UpdateLayout();
            var row = _phraseGrid.ItemContainerGenerator.ContainerFromItem(select) as DataGridRow;
            if (row == null) return;
            row.ApplyTemplate();
            var tb = FindVisualChild<TextBox>(row);
            if (tb != null)
            {
                tb.Focus();
                tb.SelectAll();
            }
        }

        private bool StepRowPosition(PhraseItem item, int delta, bool refocusBox)
        {
            if (item == null || _phrasePending || !_book.Items.Contains(item)) return false;
            int max = _book.MaxPositionFor(item.Code, item);
            int basePos = item.Position;
            if (_activeRowPosBox != null && _activeRowPosBox.IsKeyboardFocused && ReferenceEquals(_activeRowPosBox.DataContext, item))
            {
                int typed;
                if (int.TryParse(_activeRowPosBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out typed) &&
                    typed >= 1 && typed <= max)
                {
                    basePos = typed;
                }
            }
            int target = basePos + delta;
            if (target < 1 || target > max)
            {
                SetStatus("候选位置范围为 1 至 " + max, Theme.TextMuted);
                return false;
            }
            return ApplyRowPosition(item, target, refocusBox);
        }

        private bool CommitRowPosition(PhraseItem item, TextBox tb, bool refocusBox)
        {
            if (item == null || tb == null || _phrasePending || !_book.Items.Contains(item)) return false;
            int max = _book.MaxPositionFor(item.Code, item);
            int target;
            if (!int.TryParse(tb.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out target) ||
                target < 1 || target > max)
            {
                SetStatus("候选位置范围为 1 至 " + max, Theme.Danger);
                tb.Text = item.Position.ToString(CultureInfo.InvariantCulture);
                if (refocusBox) tb.SelectAll();
                return false;
            }
            if (target == item.Position)
            {
                tb.Text = item.Position.ToString(CultureInfo.InvariantCulture);
                return true;
            }
            return ApplyRowPosition(item, target, refocusBox);
        }

        private bool ApplyRowPosition(PhraseItem item, int target, bool refocusBox)
        {
            _committingRowPos = true;
            try
            {
                var updated = _book.Put(item, item.Code, item.Text, item.Group, target);
                ChangedPhrases("已将 " + updated.Code + " 词条放到第 " + updated.Position + " 位", updated);
                if (refocusBox) FocusRowPositionBox(updated);
                return true;
            }
            catch (InvalidDataException ex)
            {
                SetStatus(ex.Message, Theme.Danger);
                return false;
            }
            finally { _committingRowPos = false; }
        }

        private void RefreshGroups(string selected)
        {
            _editGroup.ItemsSource = new[] { "自动归类" }.Concat(_book.Groups).ToList();
            _groupFilter.ItemsSource = new[] { PhraseBook.All }.Concat(_book.Groups).ToList();
            _groupFilter.SelectedItem = selected;
            ResetPhraseEditor();
        }

        private bool FilterPhrase(object value)
        {
            var row = (PhraseItem)value;
            string q = _phraseQuery;
            return (_phraseCategory == PhraseBook.All || row.Group == _phraseCategory) &&
                (q.Length == 0 || row.Code.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || row.Text.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private void FilterRows()
        {
            if (_phrasesView == null) return;
            _phrasesView.Refresh();
            UpdatePhraseEditor();
        }

        private void RefreshPhrases(PhraseItem select)
        {
            _activeRowPosBox = null;
            _phraseGrid.SelectedItem = null;
            _book.Sort();
            _phrasesView = new ListCollectionView(_book.Items) { Filter = FilterPhrase };
            _phraseGrid.ItemsSource = _phrasesView;
            if (select == null) LoadPhraseEditor();
            else
            {
                if (_phraseCategory != PhraseBook.All && _phraseCategory != select.Group)
                    _groupFilter.SelectedItem = select.Group;
                if (!FilterPhrase(select)) _txtPhraseSearch.Clear();
                _phraseGrid.SelectedItem = select;
                _phraseGrid.CurrentCell = new DataGridCellInfo(select, _phraseGrid.Columns[0]);
                _phraseGrid.ScrollIntoView(select);
            }
        }

        private static T FindVisualChild<T>(DependencyObject root) where T : DependencyObject
        {
            if (root == null) return null;
            int count = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < count; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                T typed = child as T;
                if (typed != null) return typed;
                T nested = FindVisualChild<T>(child);
                if (nested != null) return nested;
            }
            return null;
        }

        private void FocusPhraseRow(PhraseItem select)
        {
            if (select == null || _phraseGrid == null) return;
            _phraseGrid.ScrollIntoView(select, _phraseGrid.Columns[0]);
            _phraseGrid.UpdateLayout();
            var row = _phraseGrid.ItemContainerGenerator.ContainerFromItem(select) as DataGridRow;
            if (row != null)
            {
                row.ApplyTemplate();
                var cell = FindVisualChild<DataGridCell>(row);
                if (cell != null && cell.Focus()) return;
                if (row.Focus()) return;
            }
            _phraseGrid.Focus();
        }

        private void ChangedPhrases(string message, PhraseItem item)
        {
            _phrasesDirty = true;
            RefreshPhrases(item);
            SetStatus(message + "，保存并重新部署后生效", Theme.Accent);
        }

        private void ResetPhraseEditor()
        {
            if (SelectedPhrase != null) _phraseGrid.SelectedItem = null;
            else LoadPhraseEditor();
        }

        private void CancelPhraseEdit()
        {
            LoadPhraseEditor();
            SetStatus(_phrasesDirty ? "已取消本次编辑，词表仍有待保存的改动" : "已取消本次编辑", Theme.TextMuted);
        }

        private void LoadPhraseEditor()
        {
            var item = SelectedPhrase;
            _loadingPhrase = true;
            try
            {
                _txtCode.Text = item == null ? "" : item.Code;
                _txtContent.Text = item == null ? "" : item.Text;
                _txtPosition.Text = item == null ? "" : item.Position.ToString();
                _editGroup.SelectedItem = item != null ? item.Group :
                    _phraseCategory == PhraseBook.All ? "自动归类" : _phraseCategory;
                _peers = item == null ? new List<PhraseItem>() : _book.Peers(item.Code, item);
            }
            finally { _loadingPhrase = false; }
            UpdatePhraseEditor();
        }

        private int DefaultDraftPosition()
        {
            return _peers.Count == 0 ? 1 : _peers[_peers.Count - 1].Position + 1;
        }

        private int MaxDraftPosition()
        {
            var item = SelectedPhrase;
            int limit = Math.Max(PhraseBook.MaxPosition, DefaultDraftPosition());
            return item != null && item.Position > limit ? item.Position : limit;
        }

        private int DraftPosition()
        {
            if (string.IsNullOrWhiteSpace(_txtPosition.Text)) return DefaultDraftPosition();
            int n;
            return int.TryParse(_txtPosition.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        private void UpdatePhraseEditor()
        {
            if (_loadingPhrase || _phrasesView == null) return;
            var item = SelectedPhrase;
            int pos = DraftPosition(), max = MaxDraftPosition();
            string code = _txtCode.Text.Trim();
            string resolvedGroup = _editGroup.SelectedIndex > 0
                ? (string)_editGroup.SelectedItem
                : PhraseBook.DefaultGroup(code, _txtContent.Text);
            _phrasePending = item == null
                ? _txtCode.Text.Length + _txtContent.Text.Length + _txtPosition.Text.Length > 0
                : item.Code != code || item.Text != _txtContent.Text ||
                  item.Position != pos || item.Group != resolvedGroup;
            // Keep the target stable while a draft is being typed or reordered.
            _phraseTools.IsEnabled = _phraseGrid.IsEnabled = !_phrasePending;
            _resetPhrase.Content = _phrasePending ? "取消编辑" : "新建";
            _commitPhrase.Content = item == null ? "添加" : "更新选中";
            _commitPhrase.IsEnabled = _phrasePending;
            UpdateDirtyIndicators();
            _deletePhrase.IsEnabled = item != null && !_phrasePending;
            _earlier.IsEnabled = pos != 1;
            _later.IsEnabled = pos != max;
            _txtPosition.Tag = "默认 " + DefaultDraftPosition().ToString(CultureInfo.InvariantCulture);
            string hint = _phrasesView.Count + " 条 · 可在列表直接调候选位置（默认第 1 位，可调 1–" + PhraseBook.MaxPosition + "）";
            _phraseCount.ToolTip = null;
            if (code.Length > 0)
            {
                hint = "候选位置 1–" + max + " · ";
                if (pos < 1 || pos > max) hint += "位置超出范围";
                else if (item != null && item.Code == code && item.Position == pos)
                    hint += _phrasePending ? "保留原位置" : "可在列表直接调整，或 Ctrl + ↑↓ / Delete";
                else
                {
                    var occupied = _peers.FirstOrDefault(x => x.Position == pos);
                    if (occupied != null)
                    {
                        if (item != null && item.Code == code && pos > item.Position)
                            hint += "移到第 " + pos + " 位，中间词条前移";
                        else
                        {
                            string name = occupied.Text;
                            if (name.Length > 12) name = name.Substring(0, char.IsHighSurrogate(name[11]) ? 11 : 12) + "…";
                            hint += "「" + name + "」顺移到第 " + (pos + 1) + " 位";
                            _phraseCount.ToolTip = "原第 " + pos + " 位 · " + occupied.Group + " · " + occupied.Text;
                        }
                    }
                    else if (pos == 1) hint += "第 1 位（首选）";
                    else
                    {
                        int defaultAhead = (pos - 1) - _peers.Count(x => x.Position < pos);
                        hint += defaultAhead > 0
                            ? "第 " + pos + " 位（前 " + defaultAhead + " 个空位留给拼音等默认候选）"
                            : "第 " + pos + " 位（排到末位）";
                    }
                }
            }
            _phraseCount.Text = hint + (_phrasePending ? " · Enter 确认，Esc 取消" : "");
        }

        private void PhraseKeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.Modifiers != ModifierKeys.None) return;
            if (sender == _txtPosition && (e.Key == Key.Up || e.Key == Key.Down))
                StepPosition(e.Key == Key.Up ? -1 : 1);
            else if (e.Key == Key.Enter)
            {
                if (!e.IsRepeat && _phrasePending) CommitPhrase();
            }
            else if (e.Key == Key.Escape && _phrasePending) CancelPhraseEdit();
            else return;
            e.Handled = true;
        }

        private void StepPosition(int delta)
        {
            int max = MaxDraftPosition();
            int pos = DraftPosition();
            int next = pos < 1 ? 1 : pos > max ? max : Math.Max(1, Math.Min(max, pos + delta));
            if (next == pos) return;
            _txtPosition.Text = next.ToString(CultureInfo.InvariantCulture);
            _txtPosition.SelectAll();
        }

        private bool CommitPhrase(int? position = null)
        {
            if (!position.HasValue && HasPendingRowPositionEdit())
            {
                var rowItem = _activeRowPosBox.DataContext as PhraseItem;
                if (!CommitRowPosition(rowItem, _activeRowPosBox, false))
                {
                    SwitchTab(0);
                    return false;
                }
            }
            if (!_phrasePending && !position.HasValue) return true;
            try
            {
                var item = _book.Put(SelectedPhrase, _txtCode.Text.Trim(), _txtContent.Text,
                    _editGroup.SelectedIndex > 0 ? (string)_editGroup.SelectedItem : null, position ?? DraftPosition());
                ChangedPhrases("已将 " + item.Code + " 词条放到第 " + item.Position + " 位", item);
                return true;
            }
            catch (InvalidDataException ex)
            {
                SwitchTab(0);
                SetStatus(ex.Message, Theme.Danger);
                return false;
            }
        }

        private void DeleteSelectedPhrase()
        {
            var item = SelectedPhrase;
            if (item == null || _phrasePending) return;
            if (MessageBox.Show(this, "删除「" + item.Group + "」中编码为 " + item.Code + " 的词条？\n" + item.Text,
                "删除快捷词", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            RemovePhrase(item);
        }

        private void RemovePhrase(PhraseItem item)
        {
            _book.Remove(item);
            ChangedPhrases("已删除词条，同编码的后续词条已前移", null);
        }

        private bool PhraseDialog(string title, UIElement content, string accept, Func<bool> validate)
        {
            return ShowModalDialog(title, content, accept, validate);
        }

        private void EditGroup(bool rename)
        {
            string old = _phraseCategory;
            if (rename && (old == PhraseBook.All || PhraseBook.BuiltIn.Contains(old))) return;
            var field = CreateStyledTextBox("分组名称，最多 32 个字符", 0);
            field.Text = rename ? old : "";
            field.MaxLength = 32;
            field.Loaded += delegate { field.Focus(); field.SelectAll(); };
            if (!PhraseDialog(rename ? "重命名分组" : "新建分组", field, "确定", delegate
            {
                string name = field.Text.Trim();
                bool dup = _book.Groups.Any(g => (!rename || !g.Equals(old, StringComparison.Ordinal)) && g.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (PhraseBook.ValidName(name) && !dup) return true;
                MessageBox.Show(Window.GetWindow(field), "请输入有效且未使用的分组名称。", rename ? "重命名分组" : "新建分组", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            })) return;
            string next = field.Text.Trim();
            if (rename && next.Equals(old, StringComparison.Ordinal)) return;
            if (rename)
            {
                _book.Groups[_book.Groups.IndexOf(old)] = next;
                foreach (var item in _book.Items.Where(x => x.Group == old)) item.Group = next;
            }
            else _book.Groups.Add(next);
            _txtPhraseSearch.Clear();
            RefreshGroups(next);
            ChangedPhrases(rename ? "已重命名分组" : "已新建分组", null);
        }

        private void RemoveGroup()
        {
            string name = _phraseCategory;
            if (name == PhraseBook.All || PhraseBook.BuiltIn.Contains(name)) return;
            if (MessageBox.Show(this, "删除「" + name + "」并将其中的词条移到「其他」？", "删除分组",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            foreach (var item in _book.Items.Where(x => x.Group == name)) item.Group = "其他";
            _book.Groups.Remove(name);
            RefreshGroups(PhraseBook.All);
            ChangedPhrases("已删除分组，保留全部词条", null);
        }

        private HashSet<string> PickGroups(IEnumerable<PhraseItem> items, bool export, ComboBox destination = null, CheckBox prepend = null)
        {
            var rows = new StackPanel();
            var choices = new Dictionary<string, CheckBox>();
            var body = new StackPanel();
            var all = CreateStyledCheckBox("全部分组");
            all.IsChecked = true;
            all.Click += delegate { foreach (var box in choices.Values) box.IsChecked = all.IsChecked; };
            body.Children.Add(all);
            var seen = export ? null : new HashSet<string>(_book.Items.Select(x => PhraseBook.Key(x.Code, x.Text)));
            foreach (var group in items.GroupBy(x => x.Group))
            {
                string caption = group.Key + "   (" + group.Count() + ")";
                if (!export)
                {
                    int added = group.Count(x => seen.Add(PhraseBook.Key(x.Code, x.Text)));
                    caption += "   新增 " + added + "，重复 " + (group.Count() - added);
                }
                var box = CreateStyledCheckBox(caption);
                box.IsChecked = true;
                box.Click += delegate { all.IsChecked = choices.Values.All(x => x.IsChecked == true); };
                choices.Add(group.Key, box);
                rows.Children.Add(box);
            }
            if (choices.Count == 0) { SetStatus("没有可用词条", Theme.Danger); return null; }
            body.Children.Add(new ScrollViewer { Content = rows, MaxHeight = Math.Min(280, Math.Max(100, SystemParameters.WorkArea.Height - 350)), VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            if (destination != null)
            {
                destination.ItemsSource = new[] { "保留文件中的分组" }.Concat(_book.Groups).ToList();
                destination.SelectedIndex = 0;
                body.Children.Add(new TextBlock { Text = "导入到", Foreground = Theme.TextPrimary, Margin = new Thickness(0, 10, 0, 4) });
                body.Children.Add(destination);
                body.Children.Add(prepend);
            }
            body.Children.Add(new TextBlock { Text = export ? "按整组导出，包含尚未保存的修改，不受搜索限制。" :
                "同编码同内容会跳过。默认追加到末尾，按权重从高到低排列，同权重保留文件顺序。", TextWrapping = TextWrapping.Wrap,
                Foreground = Theme.TextMuted, Margin = new Thickness(0, 8, 0, 0) });
            if (!PhraseDialog(export ? "选择导出分组" : "选择导入分组", body, export ? "选择文件…" : "导入", delegate
            {
                if (choices.Values.Any(x => x.IsChecked == true)) return true;
                MessageBox.Show(Window.GetWindow(body), "请至少选择一个分组。", export ? "选择导出分组" : "选择导入分组", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            })) return null;
            return new HashSet<string>(choices.Where(x => x.Value.IsChecked == true).Select(x => x.Key));
        }

        private void ImportPhrases()
        {
            var file = new OpenFileDialog { Filter = "Rime 快捷词表 (*.txt;*.tsv)|*.txt;*.tsv", Title = "导入快捷词汇" };
            if (file.ShowDialog(this) != true) return;
            try
            {
                var incoming = new PhraseBook(File.ReadAllText(file.FileName, new UTF8Encoding(false, true)));
                if (incoming.Issue != null) throw new InvalidDataException(incoming.Issue.Replace("my_phrases.txt",
                    Path.GetFileName(file.FileName)) + " 请用 Tab 分隔上屏内容、编码和可选的整数权重。");
                var destination = PhraseCombo(310);
                destination.HorizontalAlignment = HorizontalAlignment.Left;
                var prepend = CreateStyledCheckBox("将新词排在已有同编码词条之前");
                var selected = PickGroups(incoming.Items, false, destination, prepend);
                if (selected == null) return;
                string targetGroup = destination.SelectedIndex > 0 ? (string)destination.SelectedItem : null;
                int count = _book.Merge(incoming, selected, targetGroup, prepend.IsChecked == true);
                int skipped = incoming.Items.Count(x => selected.Contains(x.Group)) - count;
                if (count == 0) { SetStatus("所选词条均已存在，已跳过 " + skipped + " 条", Theme.TextMuted); return; }
                _txtPhraseSearch.Clear();
                RefreshGroups(targetGroup ?? PhraseBook.All);
                ChangedPhrases("导入 " + count + " 条，跳过重复 " + skipped + " 条", null);
            }
            catch (DecoderFallbackException) { SetStatus("导入失败：文件不是有效的 UTF-8 编码。", Theme.Danger); }
            catch (Exception ex) { SetStatus("导入失败：" + ex.Message, Theme.Danger); }
        }

        private void ExportPhrases()
        {
            var selected = PickGroups(_book.Items, true);
            if (selected == null) return;
            var file = new SaveFileDialog { FileName = "快捷词汇.txt", Filter = "Rime 快捷词表 (*.txt)|*.txt|TSV (*.tsv)|*.tsv", Title = "导出快捷词汇" };
            if (file.ShowDialog(this) != true) return;
            try
            {
                string target = Path.GetFullPath(file.FileName);
                string ext = Path.GetExtension(target).ToLowerInvariant();
                if (ext != ".txt" && ext != ".tsv") throw new IOException("请使用 .txt 或 .tsv 文件。");
                if (new[] { RimePaths.GetPhrasesFile(), RimePaths.GetKaomojiFile(), RimePaths.GetWeaselCustomFile(),
                    Path.Combine(RimePaths.GetRimeUserDir(), "custom_phrase.txt") }.Any(x => string.Equals(target, Path.GetFullPath(x), StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("不能覆盖正在使用的配置或词表，请另选文件。");
                AtomicFile.WriteUtf8NoBom(target, _book.Format(selected));
                SetStatus("已导出 " + selected.Count + " 个分组，共 " + _book.Items.Count(x => selected.Contains(x.Group)) + " 条", Theme.Success);
            }
            catch (Exception ex) { SetStatus("导出失败：" + ex.Message, Theme.Danger); }
        }
    }
}

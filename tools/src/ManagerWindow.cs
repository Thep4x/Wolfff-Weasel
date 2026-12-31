using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace RimeBar
{
    // Hosts the WPF settings UI in an isolated on-demand process so closing it frees 100% of WPF memory.
    internal static class ManagerAppHost
    {
        private static Mutex _mgrMutex;

        public static void Run()
        {
            bool createdNew;
            _mgrMutex = new Mutex(true, WolfffIpc.ManagerInstanceMutex, out createdNew);
            if (!createdNew)
            {
                WolfffIpc.Signal(WolfffIpc.FocusManagerEvent);
                return;
            }

            EventWaitHandle focusEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.FocusManagerEvent);
            EventWaitHandle syncEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.SyncManagerEvent);
            EventWaitHandle dirtyEvent = new EventWaitHandle(false, EventResetMode.ManualReset, WolfffIpc.ManagerDirtyEvent);
            EventWaitHandle stopEvent = new EventWaitHandle(false, EventResetMode.AutoReset, WolfffIpc.StopPrefix + Process.GetCurrentProcess().Id);
            ManualResetEvent shutdownEvent = new ManualResetEvent(false);

            Application app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e)
            {
                AppLog.Write("ManagerDispatcherUnhandledException", e.Exception);
                e.Handled = true;
            };

            ManagerWindow win = new ManagerWindow(null);
            win.AttachIpcDirtyEvent(dirtyEvent);

            Thread listener = new Thread(new ThreadStart(delegate
            {
                WaitHandle[] handles = new WaitHandle[] { shutdownEvent, focusEvent, syncEvent, stopEvent };
                try
                {
                    int signal;
                    while ((signal = WaitHandle.WaitAny(handles)) != 0)
                    {
                        if (win.Dispatcher.HasShutdownStarted || win.Dispatcher.HasShutdownFinished) break;
                        if (signal == 1) win.Dispatcher.BeginInvoke(new Action(delegate { ManagerWindow.BringToFront(win); }));
                        else if (signal == 2) win.Dispatcher.BeginInvoke(new Action(win.SyncFromDaemon));
                        else if (signal == 3) win.Dispatcher.BeginInvoke(new Action(delegate
                        {
                            if (!RimePaths.IsDeploying && !win.IsAnyDirty) win.Close();
                        }));
                    }
                }
                catch (ObjectDisposedException) { }
            }));
            listener.IsBackground = true;
            listener.Start();

            try
            {
                app.Run(win);
            }
            finally
            {
                try { dirtyEvent.Reset(); } catch { }
                if (win.ExitAllAfterClose) WolfffIpc.Signal(WolfffIpc.ExitAllEvent);
                shutdownEvent.Set();
                listener.Join(500);
                focusEvent.Dispose();
                syncEvent.Dispose();
                dirtyEvent.Dispose();
                stopEvent.Dispose();
                shutdownEvent.Dispose();
                try { _mgrMutex.ReleaseMutex(); } catch { }
                _mgrMutex.Dispose();
                _mgrMutex = null;
            }
        }
    }

    public partial class ManagerWindow : Window
    {
        private readonly StatusBarWindow _ownerBar;
        private EventWaitHandle _ipcDirtyEvent;
        internal bool ExitAllAfterClose { get; private set; }
        private ObservableCollection<KaomojiItem> _kaomojis = new ObservableCollection<KaomojiItem>();
        private ListCollectionView _phrasesView;
        private ICollectionView _kaomojisView;
        private PhraseBook _book;
        private string _phraseCategory = PhraseBook.All;
        private bool _phrasesDirty;
        private string _kaomojiQuery = "";
        private bool _kaomojiDirty;
        private bool _skinsDirty;
        private bool _styleDirty;

        internal bool IsAnyDirty { get { return _inputDirty || _phrasePending || HasPendingRowPositionEdit() || _phrasesDirty || _kaomojiDirty || _skinsDirty || _skinEditorDirty || _styleDirty; } }

        private DataGrid _phraseGrid;
        private TextBox _txtPhraseSearch;
        private TextBox _txtCode;
        private TextBox _txtContent;
        private TextBox _txtPosition;

        private DataGrid _kaomojiGrid;
        private TextBox _txtKaomojiSearch;
        private TextBox _txtKaoWord;
        private TextBox _txtKaoFaces;

        private TextBlock _statusLabel;
        private Button _btnSaveDeploy;

        private Grid _tabPhrasesPanel;
        private Grid _tabKaomojiPanel;
        private Grid _tabSkinsPanel;
        private ScrollViewer _tabSettingsPanel, _tabInputPanel;
        private Button _navInput;
        private Button _navPhrases;
        private Button _navKaomoji;
        private Button _navSkins;
        private Button _navSettings;

        private CheckBox _chkOnlyWeasel;
        private CheckBox _chkHideBar;
        private CheckBox _chkNotify;
        private CheckBox _chkTray;
        private CheckBox _chkAutoStart;
        private Button _btnShortcut;
        private Button _btnRemoveShortcut;
        private bool _suppressCheckEvents;

        public ManagerWindow(StatusBarWindow ownerBar)
        {
            _ownerBar = ownerBar;
            Title = "Wolfff · 设置";
            UseLayoutRounding = true;
            Width = Math.Min(1080, SystemParameters.WorkArea.Width - 24);
            Height = Math.Min(650, SystemParameters.WorkArea.Height - 48);
            MinWidth = 880;
            MinHeight = 500;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = Theme.BgMain;
            FontFamily = Theme.UiFont;
            FontSize = 16;
            Foreground = Theme.TextPrimary;
            if (Theme.AppIcon != null) Icon = Theme.AppIcon;

            SetPageTheme(LocalPrefs.ReadPageTheme(), false);
            BuildUi();
            LoadAllData();
            Closing += OnWindowClosing;
        }

        internal void AttachIpcDirtyEvent(EventWaitHandle dirtyEvent)
        {
            _ipcDirtyEvent = dirtyEvent;
            UpdateDirtyIndicators();
        }

        internal static void BringToFront(Window win)
        {
            if (win == null) return;
            if (win.WindowState == WindowState.Minimized) win.WindowState = WindowState.Normal;
            win.Topmost = true;
            if (!win.IsVisible) win.Show();
            win.Activate();
            win.Topmost = false;
            IntPtr hwnd = new WindowInteropHelper(win).Handle;
            if (hwnd != IntPtr.Zero) NativeMethods.SetForegroundWindow(hwnd);
        }

        internal void SyncFromDaemon()
        {
            LocalPrefs.InvalidateCache();
            SyncDisplayChecks();
            if (_guard != null) _guard.IsChecked = LocalPrefs.GetFlag("game_guard", true);
            if (!_inputDirty)
            {
                try { LoadInput(new InputConfig(RimePaths.GetRimeUserDir())); }
                catch (Exception ex) { AppLog.Write("ManagerWindow.SyncFromDaemon", ex); }
            }
        }

        private void OnWindowClosing(object sender, CancelEventArgs e)
        {
            if (!IsAnyDirty) return;
            MessageBoxResult res = MessageBox.Show(
                this,
                "你有尚未保存的修改（输入配置、快捷词汇、颜文字、皮肤或排版），是否现在保存并重新部署？",
                "未保存的修改",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (res == MessageBoxResult.Cancel)
            {
                ExitAllAfterClose = false;
                e.Cancel = true;
                return;
            }
            if (res == MessageBoxResult.Yes)
            {
                if (RimePaths.IsDeploying)
                {
                    ExitAllAfterClose = false;
                    SetStatus("正在部署中，请稍候再保存", Theme.Accent);
                    e.Cancel = true;
                    return;
                }
                if (!CommitPhrase())
                {
                    ExitAllAfterClose = false;
                    MessageBox.Show(this, _statusLabel.Text, "无法保存快捷词修改",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    e.Cancel = true;
                    return;
                }
                if (!TryCommitPendingSkinChanges(false))
                {
                    ExitAllAfterClose = false;
                    MessageBox.Show(this, _statusLabel.Text, "无法保存皮肤修改",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    e.Cancel = true;
                    return;
                }
                try
                {
                    SaveDirtyFiles();
                    if (_ownerBar != null) _ownerBar.DeployWithBalloon();
                    else if (ExitAllAfterClose) RimePaths.StartDeployDetached();
                    else if (!WolfffIpc.Signal(WolfffIpc.DeployBarEvent)) RimePaths.QueueDeploy(null);
                }
                catch (Exception ex)
                {
                    ExitAllAfterClose = false;
                    AppLog.Write("ManagerWindow.OnWindowClosing", ex);
                    MessageBox.Show(this, "保存失败，窗口已保留：\n" + ex.Message, "保存失败",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    e.Cancel = true;
                }
            }
        }

        private ConfigFile _phraseFile, _kaomojiFile, _weaselFile;
        private string _phraseIssue, _kaomojiIssue;

        private string FormatWeasel(bool applyStyle, bool applySkin = false)
        {
            string updated = _weaselFile.Text ?? "patch:\n";
            if (_skinsDirty)
                updated = SkinStore.RewriteWeaselCustomContent(updated, _skins, _activeLightSkin, _activeDarkSkin);
            else if (applySkin)
                updated = SkinStore.PatchActiveSkins(updated, _activeLightSkin, _activeDarkSkin);
            return applyStyle ? WeaselStyleSettings.PatchWeaselCustomContent(updated, _styleSettings) : updated;
        }

        private void SaveDirtyFiles(bool applySkin = false)
        {
            // Validate all pending edits before replacing the first file.
            if (_phrasesDirty && _phraseIssue != null) throw new InvalidDataException(_phraseIssue);
            if (_kaomojiDirty && _kaomojiIssue != null) throw new InvalidDataException(_kaomojiIssue);
            string triggerErr;
            if (_inputDirty && !ValidateInputTriggers(out triggerErr)) throw new InvalidDataException(triggerErr);
            string phrases = _phrasesDirty ? _book.Format(null) : null;
            string kaomoji = _kaomojiDirty ? DataStore.FormatKaomoji(_kaomojis) : null;
            string weasel = _skinsDirty || _styleDirty || applySkin ? FormatWeasel(_styleDirty, applySkin) : null;

            var changes = new List<KeyValuePair<ConfigFile, string>>();
            Action<ConfigFile, string> add = delegate(ConfigFile file, string text)
            {
                if (text != null) changes.Add(new KeyValuePair<ConfigFile, string>(file, text));
            };
            add(_phraseFile, phrases);
            add(_kaomojiFile, kaomoji);
            add(_weaselFile, weasel);
            bool needPhrasePos = _phrasesDirty && _book != null && _book.HasCustomPositions();
            bool reloadInput = _inputDirty;
            if (_inputDirty)
                _input.PrepareChanges(ReadCurrentProfile(), _alternateMenu.IsChecked == true, needPhrasePos, add);
            else if (needPhrasePos)
                reloadInput = _input.PreparePhrasePos(add);
            if (needPhrasePos) RimePaths.PreparePhrasePosLua(RimePaths.GetRimeUserDir(), add);
            ConfigFile.SaveAll(changes);
            _phrasesDirty = _kaomojiDirty = _skinsDirty = _styleDirty = false;
            if (reloadInput) LoadInput(new InputConfig(RimePaths.GetRimeUserDir()));
            UpdateDirtyIndicators();
        }

        private void BuildUi()
        {
            Grid root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            Border header = new Border
            {
                Background = Theme.BgWhite,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(18, 12, 18, 12)
            };

            DockPanel headerDock = new DockPanel();
            StackPanel titleStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleStack.Children.Add(new Border
            {
                Width = 4,
                Height = 18,
                CornerRadius = new CornerRadius(2),
                Background = Theme.Accent,
                Margin = new Thickness(0, 0, 10, 0)
            });
            titleStack.Children.Add(new TextBlock
            {
                Text = "Wolfff",
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong,
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(titleStack, Dock.Left);
            headerDock.Children.Add(titleStack);

            StackPanel navTabs = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            _navInput = CreateNavTab("输入配置", delegate { SwitchTab(4); });
            _navPhrases = CreateNavTab("快捷词汇", delegate { SwitchTab(0); });
            _navKaomoji = CreateNavTab("颜文字联想", delegate { SwitchTab(1); });
            _navSkins = CreateNavTab("外观皮肤", delegate { SwitchTab(2); });
            _navSettings = CreateNavTab("快捷设置", delegate { SwitchTab(3); });
            navTabs.Children.Add(_navInput);
            navTabs.Children.Add(_navPhrases);
            navTabs.Children.Add(_navKaomoji);
            navTabs.Children.Add(_navSkins);
            navTabs.Children.Add(_navSettings);
            DockPanel.SetDock(navTabs, Dock.Right);
            headerDock.Children.Add(navTabs);
            // Only the space left by the title and navigation can host artwork.
            _headerArt = new Viewbox { StretchDirection = StretchDirection.DownOnly,
                Height = 32, Margin = new Thickness(8, 0, 8, 0), IsHitTestVisible = false };
            headerDock.Children.Add(_headerArt);

            _pageHeader = header;
            _pageBrand = (TextBlock)titleStack.Children[1];
            _pageMark = (Border)titleStack.Children[0];
            header.Child = headerDock;
            Grid.SetRow(header, 0);
            root.Children.Add(header);

            Grid contentHost = new Grid { Margin = new Thickness(18, 14, 18, 12) };
            _tabPhrasesPanel = new Grid();
            _tabKaomojiPanel = new Grid();
            _tabSkinsPanel = new Grid();
            _tabInputPanel = BuildInputTab();
            contentHost.Children.Add(_tabInputPanel);
            _tabSettingsPanel = BuildSettingsTab();
            contentHost.Children.Add(_tabPhrasesPanel);
            contentHost.Children.Add(_tabKaomojiPanel);
            contentHost.Children.Add(_tabSkinsPanel);
            contentHost.Children.Add(_tabSettingsPanel);
            Grid.SetRow(contentHost, 1);
            root.Children.Add(contentHost);

            Border footer = new Border
            {
                Background = Theme.BgWhite,
                BorderBrush = Theme.Divider,
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            Border footerRim = new Border
            {
                Padding = new Thickness(18, 10, 18, 10)
            };

            DockPanel footerDock = new DockPanel();
            _statusLabel = new TextBlock
            {
                Text = "就绪",
                FontSize = 15,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center
            };
            _statusLabel.TextTrimming = TextTrimming.CharacterEllipsis;
            _statusLabel.SetBinding(ToolTipProperty, new Binding("Text") { Source = _statusLabel });

            StackPanel footerBtns = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right
            };
            Button btnReload = CreateSecondaryButton("重新加载", delegate
            {
                if (IsAnyDirty)
                {
                    MessageBoxResult confirm = MessageBox.Show(
                        this,
                        "当前有未保存的修改，重新加载会丢弃这些改动。确定继续吗？",
                        "放弃未保存修改",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Warning);
                    if (confirm != MessageBoxResult.Yes) return;
                }
                try { LoadAllData(); }
                catch (Exception ex) { SetStatus("重新加载失败：" + ex.Message, Theme.Danger); }
            });
            btnReload.Margin = new Thickness(0, 0, 8, 0);

            _btnSaveDeploy = CreatePrimaryButton("保存并重新部署", SaveAndDeployAll);
            footerBtns.Children.Add(btnReload);
            footerBtns.Children.Add(_btnSaveDeploy);
            DockPanel.SetDock(footerBtns, Dock.Right);
            footerDock.Children.Add(footerBtns);
            _statusWell = new Border
            {
                Child = _statusLabel
            };
            _statusWellOuter = new Border
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                SnapsToDevicePixels = true,
                Child = _statusWell
            };
            footerDock.Children.Add(_statusWellOuter);

            _pageFooter = footer;
            _pageFooterRim = footerRim;
            footerRim.Child = footerDock;
            footer.Child = footerRim;
            Grid.SetRow(footer, 2);
            root.Children.Add(footer);

            StylePageHeader();
            Content = root;
            SwitchTab(4);
        }

        private Grid BuildKaomojiTab()
        {
            Grid g = new Grid();
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            DockPanel topRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            _txtKaomojiSearch = CreateStyledTextBox("搜索触发中文词或颜文字...", 300);
            _txtKaomojiSearch.TextChanged += delegate
            {
                _kaomojiQuery = _txtKaomojiSearch.Text.Trim();
                if (_kaomojisView != null) _kaomojisView.Refresh();
            };
            DockPanel.SetDock(_txtKaomojiSearch, Dock.Left);
            topRow.Children.Add(_txtKaomojiSearch);

            topRow.Children.Add(new TextBlock
            {
                Text = "打中文词时自动附带联想颜文字，可在「输入配置」调整",
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Right
            });
            Grid.SetRow(topRow, 0);
            g.Children.Add(topRow);

            _kaomojiGrid = CreateStyledDataGrid();
            _kaomojiGrid.Columns.Add(CreateTextColumn("触发中文词", "Word", new DataGridLength(155)));
            _kaomojiGrid.Columns.Add(CreateTextColumn("联想颜文字（多个以空格分隔）", "Faces", new DataGridLength(1, DataGridLengthUnitType.Star)));
            _kaomojiGrid.SelectionChanged += delegate
            {
                KaomojiItem sel = _kaomojiGrid.SelectedItem as KaomojiItem;
                if (sel != null)
                {
                    _txtKaoWord.Text = sel.Word;
                    _txtKaoFaces.Text = sel.Faces;
                }
            };
            ContentControl gridCard = CreateThemedWell(_kaomojiGrid);
            Grid.SetRow(gridCard, 1);
            g.Children.Add(gridCard);

            Grid editGrid = new Grid();
            editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
            editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            editGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            editGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            editGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            AddFieldLabel(editGrid, "触发中文词", 0);
            AddFieldLabel(editGrid, "对应颜文字（多个用空格隔开，单个颜文字内不含空格）", 2);

            _txtKaoWord = CreateStyledTextBox("如 开心", 0);
            Grid.SetRow(_txtKaoWord, 1); Grid.SetColumn(_txtKaoWord, 0);
            editGrid.Children.Add(_txtKaoWord);

            _txtKaoFaces = CreateStyledTextBox("如 (≧▽≦) (*^▽^*)", 0);
            _txtKaoFaces.KeyDown += delegate(object s, KeyEventArgs e) { if (e.Key == Key.Enter) AddKaomojiFromInputs(); };
            Grid.SetRow(_txtKaoFaces, 1); Grid.SetColumn(_txtKaoFaces, 2);
            editGrid.Children.Add(_txtKaoFaces);

            StackPanel actionBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            Button btnAdd = CreatePrimaryButton("+ 添加", AddKaomojiFromInputs);
            btnAdd.Margin = new Thickness(0, 0, 6, 0);
            Button btnUpd = CreateSecondaryButton("更新选中", UpdateSelectedKaomoji);
            btnUpd.Margin = new Thickness(0, 0, 6, 0);
            Button btnDel = CreateDangerButton("删除", DeleteSelectedKaomoji);
            actionBtns.Children.Add(btnAdd);
            actionBtns.Children.Add(btnUpd);
            actionBtns.Children.Add(btnDel);
            Grid.SetRow(actionBtns, 1); Grid.SetColumn(actionBtns, 4);
            editGrid.Children.Add(actionBtns);

            ContentControl editCard = CreateThemedCard(editGrid, new Thickness(12, 10, 12, 10), new Thickness(0, 10, 0, 0));
            Grid.SetRow(editCard, 2);
            g.Children.Add(editCard);
            return g;
        }

        private ScrollViewer BuildSettingsTab()
        {
            ScrollViewer sv = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            StackPanel stack = new StackPanel();

            WrapPanel btnRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
            Button b1 = CreatePrimaryButton("一键重新部署", delegate { TriggerDeployAsync("正在重新部署小狼毫..."); });
            b1.Margin = new Thickness(0, 0, 8, 6);
            Button b2 = CreateSecondaryButton("打开小狼毫输入法设定", RimePaths.OpenWeaselSettings);
            b2.Margin = new Thickness(0, 0, 8, 6);
            Button b3 = CreateSecondaryButton("打开用户文件夹", RimePaths.OpenUserFolder);
            b3.Margin = new Thickness(0, 0, 8, 6);
            Button b4 = CreateSecondaryButton("编辑外观配置 (weasel.custom.yaml)", delegate
            {
                string f = RimePaths.GetWeaselCustomFile();
                if (File.Exists(f)) Process.Start(new ProcessStartInfo(f) { UseShellExecute = true });
            });
            b4.Margin = new Thickness(0, 0, 8, 6);
            Button bBackup = CreateSecondaryButton("一键备份本机配置…", BackupLocalConfig);
            bBackup.ToolTip = "将本机自定义 YAML、快捷词表、颜文字、Lua 脚本与 Wolfff 偏好打包为 ZIP 备份";
            bBackup.Margin = new Thickness(0, 0, 8, 6);
            Button b5 = CreateDangerButton("退出 Wolfff", delegate
            {
                if (_ownerBar != null) _ownerBar.RequestExit();
                else
                {
                    ExitAllAfterClose = true;
                    Close();
                }
            });
            b5.Margin = new Thickness(0, 0, 0, 6);

            btnRow.Children.Add(b1);
            btnRow.Children.Add(b2);
            btnRow.Children.Add(b3);
            btnRow.Children.Add(b4);
            btnRow.Children.Add(bBackup);
            btnRow.Children.Add(b5);


            StackPanel switchContent = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            _chkOnlyWeasel = CreateStyledCheckBox("仅在使用小狼毫输入法时显示悬浮状态栏（切微软拼音 / 英文自动隐藏）");
            _chkOnlyWeasel.Checked += OnOnlyWeaselToggle;
            _chkOnlyWeasel.Unchecked += OnOnlyWeaselToggle;

            _chkHideBar = CreateStyledCheckBox("隐藏悬浮状态栏（仅保留任务栏右下角托盘图标右键菜单）");
            _chkHideBar.Checked += OnHideBarToggle;
            _chkHideBar.Unchecked += OnHideBarToggle;

            _chkNotify = CreateStyledCheckBox("切换简繁 / 全半角 / 标点时显示小狼毫光标气泡提示（修改后自动部署）");
            _chkNotify.Checked += OnNotifyToggle;
            _chkNotify.Unchecked += OnNotifyToggle;

            _chkTray = CreateStyledCheckBox("在任务栏托盘显示独立小狼毫图标（修改后自动部署）");
            _chkTray.Checked += OnTrayToggle;
            _chkTray.Unchecked += OnTrayToggle;

            _chkAutoStart = CreateStyledCheckBox("开机自动启动 Wolfff（状态栏与托盘图标）");
            _chkAutoStart.Checked += OnAutoStartToggle;
            _chkAutoStart.Unchecked += OnAutoStartToggle;

            switchContent.Children.Add(_chkOnlyWeasel);
            switchContent.Children.Add(_chkHideBar);
            switchContent.Children.Add(_chkNotify);
            switchContent.Children.Add(_chkTray);
            switchContent.Children.Add(_chkAutoStart);
            StackPanel shortcutRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            _btnShortcut = CreateSecondaryButton("创建开始菜单快捷方式（Ctrl + Alt + Shift + W）", CreateManagerShortcut);
            _btnRemoveShortcut = CreateDangerButton("移除快捷方式", RemoveManagerShortcut);
            _btnRemoveShortcut.Margin = new Thickness(8, 0, 0, 0);
            shortcutRow.Children.Add(_btnShortcut);
            shortcutRow.Children.Add(_btnRemoveShortcut);
            switchContent.Children.Add(shortcutRow);
            stack.Children.Add(CreateSettingsCard("界面与启动", switchContent));
            stack.Children.Add(CreateSettingsCard("常用操作", btnRow));

            StackPanel infoContent = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            infoContent.Children.Add(CreateInfoLine("托盘图标操作", "左键单击打开本窗口；右键弹出菜单，可一键切换场景模式、切简繁/全半角/标点（自动切回上一输入窗口焦点）、显隐悬浮栏与重新部署。"));
            infoContent.Children.Add(CreateInfoLine("左右 Shift", "在「输入配置」中分别设置左右 Shift 的行为"));
            infoContent.Children.Add(CreateInfoLine("启动 Wolfff", "关闭设置后可点托盘图标。完全退出后，可用上方创建的快捷方式（Ctrl + Alt + Shift + W）或再次运行 RimeBar.exe --manager。"));
            infoContent.Children.Add(CreateInfoLine("F4 / Ctrl + 反引号", "在小狼毫输入框内呼出方案选单。旧配置只绑定 F4 时，可在「输入配置」勾选备用键并保存部署。"));
            infoContent.Children.Add(CreateInfoLine("Ctrl+Shift+3 / 4 / 5", "分别切换 中英标点 / 简繁 / 全半角（注：Ctrl+Shift+5 在 Excel 中可能与百分比快捷键冲突）"));
            infoContent.Children.Add(CreateInfoLine("自定义标点", "中文下 \" / ' / [ 成对上屏 “” / ‘’ / 【】（打拼音时 [ 保留以词定字），< 出 <>、> 出 >；小狼毫英文状态默认 < 出 《》、> 出 》，可在输入配置中改为原生尖括号。"));
            infoContent.Children.Add(CreateInfoLine("Ctrl+BackSpace / Tab", "快速删掉整个打错的音节 / 按音节跳转修改错字"));
            infoContent.Children.Add(CreateInfoLine("快捷词", "在「快捷词汇」中添加自己的触发编码，保存并重新部署后使用。"));
            infoContent.Children.Add(CreateInfoLine("自动检测机制", "切窗即时触发，后台 MTA 线程按需读取任务栏输入指示按钮（关闭自动隐藏或隐藏悬浮栏时停用后台任务栏检测，空闲自动降频），找不到按钮时回退键盘布局与 TSF。"));
            infoContent.Children.Add(CreateInfoLine("按钮状态说明", "小狼毫未开放外部读取各窗口内部开关状态的接口，状态栏仅记录点击次数；若不一致可在托盘右键重置显示。"));
            infoContent.Children.Add(CreateInfoLine("当前配置目录", RimePaths.GetRimeUserDir()));
            infoContent.Children.Add(CreateInfoLine("Wolfff " + typeof(Program).Assembly.GetName().Version.ToString(3),
                (File.Exists(RimePaths.GetDeployerExe()) ? "已找到小狼毫部署器" : "未找到小狼毫部署器，请检查安装") + " · " +
                (File.Exists(Path.Combine(RimePaths.GetRimeUserDir(), "rime_ice.schema.yaml")) ? "已找到雾凇拼音方案" : "未找到雾凇拼音，请检查用户目录")));
            infoContent.Children.Add(CreateInfoLine("隐私与日志", "设置保存在本机。异常日志位于 %TEMP%\\rimebar_error.log，分享前请检查个人路径。"));
            stack.Children.Add(CreateSettingsCard("快捷键速查与说明", infoContent));

            sv.Content = stack;
            return sv;
        }

        private static ContentControl CreateThemedCard(UIElement body, Thickness padding, Thickness margin)
        {
            var card = new ContentControl
            {
                Content = body,
                Padding = padding,
                Margin = margin
            };
            card.SetResourceReference(FrameworkElement.StyleProperty, "PageCardStyle");
            return card;
        }

        private static ContentControl CreateThemedWell(UIElement body)
        {
            var well = new ContentControl
            {
                Content = body,
                Padding = new Thickness(1)
            };
            well.SetResourceReference(FrameworkElement.StyleProperty, "PageWellStyle");
            return well;
        }

        private static ContentControl CreateSettingsCard(string title, UIElement body)
        {
            StackPanel sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 18,
                FontWeight = FontWeights.SemiBold,
                Foreground = Theme.TextStrong
            });
            sp.Children.Add(body);
            return CreateThemedCard(sp, new Thickness(16, 13, 16, 13), new Thickness(0, 0, 0, 10));
        }

        private static UIElement CreateInfoLine(string key, string desc)
        {
            Grid row = new Grid { Margin = new Thickness(0, 4, 0, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(195) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock k = new TextBlock { Text = key, FontSize = 15, FontWeight = FontWeights.Medium, Foreground = Theme.Accent };
            TextBlock d = new TextBlock { Text = desc, FontSize = 15, Foreground = Theme.TextPrimary, TextWrapping = TextWrapping.Wrap };
            Grid.SetColumn(k, 0);
            Grid.SetColumn(d, 1);
            row.Children.Add(k);
            row.Children.Add(d);
            return row;
        }

        private static CheckBox CreateStyledCheckBox(string label)
        {
            return new CheckBox
            {
                Content = label,
                FontSize = 15.5,
                Foreground = Theme.TextPrimary,
                Margin = new Thickness(0, 6, 0, 6),
                VerticalContentAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
        }

        public void SyncDisplayChecks()
        {
            if (_chkOnlyWeasel == null || _chkHideBar == null) return;
            _suppressCheckEvents = true;
            _chkOnlyWeasel.IsChecked = _ownerBar != null ? _ownerBar.OnlyWhenWeasel : LocalPrefs.GetOnlyWhenWeasel();
            _chkHideBar.IsChecked = _ownerBar != null ? _ownerBar.HideFloatingBar : LocalPrefs.GetHideFloatingBar();
            _suppressCheckEvents = false;
        }

        private void OnOnlyWeaselToggle(object sender, RoutedEventArgs e)
        {
            if (_suppressCheckEvents) return;
            bool val = _chkOnlyWeasel.IsChecked == true;
            if (_ownerBar != null) _ownerBar.OnlyWhenWeasel = val;
            else
            {
                LocalPrefs.SetOnlyWhenWeasel(val);
                WolfffIpc.Signal(WolfffIpc.ReloadBarEvent);
            }
            SetStatus(val ? "✓ 已设为仅在使用小狼毫时显示状态栏" : "已设为始终显示悬浮状态栏", Theme.Success);
        }

        private void OnHideBarToggle(object sender, RoutedEventArgs e)
        {
            if (_suppressCheckEvents) return;
            bool val = _chkHideBar.IsChecked == true;
            if (_ownerBar != null) _ownerBar.HideFloatingBar = val;
            else
            {
                LocalPrefs.SetHideFloatingBar(val);
                WolfffIpc.Signal(WolfffIpc.ReloadBarEvent);
            }
            SetStatus(val ? "✓ 已隐藏悬浮栏，仅保留右下角托盘图标右键菜单" : "已恢复显示悬浮状态栏", Theme.Success);
        }

        private void RollbackCheck(CheckBox cb, bool oldVal)
        {
            _suppressCheckEvents = true;
            cb.IsChecked = oldVal;
            _suppressCheckEvents = false;
        }

        private void OnNotifyToggle(object sender, RoutedEventArgs e)
        {
            if (_suppressCheckEvents) return;
            bool targetVal = _chkNotify.IsChecked == true;
            if (RimePaths.IsDeploying)
            {
                RollbackCheck(_chkNotify, !targetVal);
                SetStatus("正在部署中，请稍候再修改", Theme.Accent);
                return;
            }
            try
            {
                _weaselFile.Save(YamlPatch.PatchBool(_weaselFile.Text, "show_notifications", targetVal));
                TriggerDeployAsync("已更新提示气泡设置，正在重新部署...");
            }
            catch (Exception ex)
            {
                RollbackCheck(_chkNotify, !targetVal);
                SetStatus("保存失败：" + ex.Message, Theme.Danger);
            }
        }

        private void OnTrayToggle(object sender, RoutedEventArgs e)
        {
            if (_suppressCheckEvents) return;
            bool targetVal = _chkTray.IsChecked == true;
            if (RimePaths.IsDeploying)
            {
                RollbackCheck(_chkTray, !targetVal);
                SetStatus("正在部署中，请稍候再修改", Theme.Accent);
                return;
            }
            try
            {
                _weaselFile.Save(YamlPatch.PatchBool(_weaselFile.Text, "style/display_tray_icon", targetVal));
                TriggerDeployAsync("已更新托盘图标设置，正在重新部署...");
            }
            catch (Exception ex)
            {
                RollbackCheck(_chkTray, !targetVal);
                SetStatus("保存失败：" + ex.Message, Theme.Danger);
            }
        }

        private static string GetManagerShortcutPath()
        {
            string folder = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            return string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "Wolfff 设置.lnk");
        }

        private void SyncShortcutButtons()
        {
            if (_btnShortcut == null || _btnRemoveShortcut == null) return;
            string path = GetManagerShortcutPath();
            bool exists = !string.IsNullOrEmpty(path) && File.Exists(path);
            _btnShortcut.Content = exists
                ? "更新开始菜单快捷方式（Ctrl + Alt + Shift + W）"
                : "创建开始菜单快捷方式（Ctrl + Alt + Shift + W）";
            _btnRemoveShortcut.Visibility = exists ? Visibility.Visible : Visibility.Collapsed;
        }

        private void CreateManagerShortcut()
        {
            try
            {
                string path = GetManagerShortcutPath();
                if (string.IsNullOrEmpty(path)) throw new IOException("找不到当前用户的开始菜单。");
                bool exists = File.Exists(path);
                if (exists && MessageBox.Show(this,
                    "开始菜单已存在「Wolfff 设置」快捷方式，是否重新写入并设为 Ctrl + Alt + Shift + W？\n（若曾手动修改过快捷方式属性，覆盖后将重置为默认热键）",
                    "更新开始菜单快捷方式", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes)
                {
                    return;
                }
                RimePaths.WriteManagerShortcut(path);
                SyncShortcutButtons();
                SetStatus((exists ? "已更新" : "已创建") + "「Wolfff 设置」。退出后可从开始菜单或用 Ctrl + Alt + Shift + W 启动。", Theme.Success);
            }
            catch (Exception ex) { SetStatus("创建快捷方式失败：" + ex.Message, Theme.Danger); }
        }

        private void RemoveManagerShortcut()
        {
            try
            {
                string path = GetManagerShortcutPath();
                if (!string.IsNullOrEmpty(path) && File.Exists(path)) File.Delete(path);
                SyncShortcutButtons();
                SetStatus("已移除开始菜单快捷方式「Wolfff 设置」。", Theme.Success);
            }
            catch (Exception ex) { SetStatus("移除快捷方式失败：" + ex.Message, Theme.Danger); }
        }

        private void BackupLocalConfig()
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "导出本机 Wolfff / Rime 配置备份",
                Filter = "ZIP 压缩包 (*.zip)|*.zip",
                DefaultExt = ".zip",
                FileName = "Wolfff-backup-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".zip",
                InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
            };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                int count = RimePaths.ExportLocalBackupZip(dlg.FileName);
                SetStatus("✓ 已备份 " + count + " 个本机配置文件到 " + dlg.FileName, Theme.Success);
            }
            catch (Exception ex)
            {
                AppLog.Write("ManagerWindow.BackupLocalConfig", ex);
                SetStatus("备份失败：" + ex.Message, Theme.Danger);
            }
        }

        private void OnAutoStartToggle(object sender, RoutedEventArgs e)
        {
            if (_suppressCheckEvents) return;
            bool enable = _chkAutoStart.IsChecked == true;
            try
            {
                RimePaths.SetAutoStart(enable);
                SetStatus(enable ? "✓ 已开启开机自动启动 Wolfff" : "已关闭开机自动启动", Theme.Success);
            }
            catch (Exception ex)
            {
                RollbackCheck(_chkAutoStart, !enable);
                SetStatus("设置开机启动失败：" + ex.Message, Theme.Danger);
            }
        }

        private void LoadAllData()
        {
            InputConfig input = new InputConfig(RimePaths.GetRimeUserDir());
            ConfigFile phrasesFile = _phraseGrid == null ? null : new ConfigFile(RimePaths.GetPhrasesFile());
            ConfigFile kaomojiFile = _kaomojiGrid == null ? null : new ConfigFile(RimePaths.GetKaomojiFile());
            ConfigFile weaselFile = new ConfigFile(RimePaths.GetWeaselCustomFile());
            _phraseFile = phrasesFile;
            _kaomojiFile = kaomojiFile;
            _weaselFile = weaselFile;
            if (_phraseGrid != null) LoadPhraseData();
            if (_kaomojiGrid != null) LoadKaomojiData();

            LoadInput(input);
            if (_skinGrid != null) LoadSkinsData();
            if (_followBar != null) _followBar.IsChecked = LocalPrefs.GetFlag("follow_skin", false);
            Theme.Refresh();

            _suppressCheckEvents = true;
            _chkOnlyWeasel.IsChecked = _ownerBar != null ? _ownerBar.OnlyWhenWeasel : LocalPrefs.GetOnlyWhenWeasel();
            _chkHideBar.IsChecked = _ownerBar != null ? _ownerBar.HideFloatingBar : LocalPrefs.GetHideFloatingBar();
            _chkNotify.IsChecked = YamlPatch.ReadBool(_weaselFile.Text, "show_notifications", false);
            _chkTray.IsChecked = YamlPatch.ReadBool(_weaselFile.Text, "style/display_tray_icon", false);
            _chkAutoStart.IsChecked = RimePaths.IsAutoStartEnabled();
            _suppressCheckEvents = false;
            SyncShortcutButtons();

            _phrasesDirty = false;
            _kaomojiDirty = false;
            _skinsDirty = false;
            UpdateDirtyIndicators();
            if (_phraseIssue != null || _kaomojiIssue != null) SetStatus(_phraseIssue ?? _kaomojiIssue, Theme.Danger);
            else SetStatus("已加载本机配置", Theme.TextMuted);
        }

        private void LoadPhraseData()
        {
            _book = new PhraseBook(_phraseFile.Text);
            _phraseIssue = _book.Issue;
            _phrasesView = null;
            _txtPhraseSearch.Clear();
            RefreshGroups(PhraseBook.All);
            RefreshPhrases(null);
            _tabPhrasesPanel.IsEnabled = _phraseIssue == null;
            if (_phraseIssue != null) SetStatus(_phraseIssue, Theme.Danger);
        }

        private void LoadKaomojiData()
        {
            _txtKaoWord.Clear();
            _txtKaoFaces.Clear();
            _kaomojis = new ObservableCollection<KaomojiItem>(DataStore.LoadKaomoji(_kaomojiFile.Text, out _kaomojiIssue));
            _kaomojisView = CollectionViewSource.GetDefaultView(_kaomojis);
            _kaomojisView.Filter = FilterKaomoji;
            _kaomojiGrid.ItemsSource = _kaomojisView;
            if (_kaomojiIssue != null) SetStatus(_kaomojiIssue, Theme.Danger);
        }

        private bool FilterKaomoji(object obj)
        {
            KaomojiItem item = obj as KaomojiItem;
            if (item == null) return false;
            string q = _kaomojiQuery;
            if (string.IsNullOrEmpty(q)) return true;
            return (item.Word != null && item.Word.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                || (item.Faces != null && item.Faces.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        private bool TryReadKaomojiInputs(out string word, out string faces)
        {
            word = (_txtKaoWord.Text ?? "").Trim();
            faces = Regex.Replace((_txtKaoFaces.Text ?? "").Trim().Replace("\t", " "), "\\s+", " ");
            if (string.IsNullOrEmpty(word) || string.IsNullOrEmpty(faces))
            {
                SetStatus("请先填写「触发中文词」和「对应颜文字」", Theme.Danger);
                return false;
            }
            if (word.Any(c => char.IsWhiteSpace(c) || char.IsControl(c)) || faces.Any(char.IsControl))
            {
                SetStatus("触发词不能包含空格或控制字符，颜文字不能包含换行或控制字符", Theme.Danger);
                return false;
            }
            return true;
        }

        private void AddKaomojiFromInputs()
        {
            string word, faces;
            if (!TryReadKaomojiInputs(out word, out faces)) return;
            KaomojiItem existing = _kaomojis.FirstOrDefault(k => k.Word == word);
            if (existing != null)
            {
                List<string> merged = new List<string>();
                HashSet<string> seenTokens = new HashSet<string>(StringComparer.Ordinal);
                foreach (string tok in ((existing.Faces ?? "") + " " + faces).Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    if (seenTokens.Add(tok)) merged.Add(tok);
                }
                existing.Faces = string.Join(" ", merged.ToArray());
                _kaomojiGrid.SelectedItem = existing;
                _kaomojiGrid.ScrollIntoView(existing);
                _txtKaoFaces.Clear();
                _kaomojiDirty = true;
                SetStatus("触发词「" + word + "」已存在，已追加合并去重（保存并部署后生效）", Theme.Accent);
                return;
            }
            KaomojiItem item = new KaomojiItem { Word = word, Faces = faces };
            _kaomojis.Insert(0, item);
            _kaomojiGrid.SelectedItem = item;
            _kaomojiGrid.ScrollIntoView(item);
            _txtKaoWord.Clear();
            _txtKaoFaces.Clear();
            _kaomojiDirty = true;
            SetStatus("已添加颜文字联想（点击右下角「保存并重新部署」生效）", Theme.Accent);
        }

        private void UpdateSelectedKaomoji()
        {
            KaomojiItem sel = _kaomojiGrid.SelectedItem as KaomojiItem;
            if (sel == null)
            {
                SetStatus("请先在表格选中要修改的颜文字词条", Theme.Danger);
                return;
            }
            string word, faces;
            if (!TryReadKaomojiInputs(out word, out faces)) return;
            if (_kaomojis.Any(k => !ReferenceEquals(k, sel) && k.Word == word))
            {
                SetStatus("触发词「" + word + "」已存在，请直接编辑该词条", Theme.Danger);
                return;
            }
            sel.Word = word;
            sel.Faces = faces;
            _kaomojisView.Refresh();
            _kaomojiDirty = true;
            SetStatus("已更新颜文字联想（点击右下角「保存并重新部署」生效）", Theme.Accent);
        }

        private void DeleteSelectedKaomoji()
        {
            KaomojiItem sel = _kaomojiGrid.SelectedItem as KaomojiItem;
            if (sel == null) return;
            _kaomojis.Remove(sel);
            _kaomojiDirty = true;
            SetStatus("已删除颜文字词条（点击右下角「保存并重新部署」生效）", Theme.Accent);
        }

        private void SaveAndDeployAll()
        {
            if (RimePaths.IsDeploying)
            {
                SetStatus("正在部署中，请稍候...", Theme.Accent);
                return;
            }
            bool onSkinEditor = _imeSkins != null && _tabSkinsPanel.Visibility == Visibility.Visible && _imeSkins.Visibility == Visibility.Visible;
            bool onColorEditor = onSkinEditor && _skinSubColorPanel != null && _skinSubColorPanel.Visibility == Visibility.Visible;
            if (!CommitPhrase() || !TryCommitPendingSkinChanges(onColorEditor)) return;

            string prevLight = _activeLightSkin;
            string switchedSkinName = null;
            if (onSkinEditor)
            {
                WeaselSkin sel = _skinGrid != null ? (_skinGrid.SelectedItem as WeaselSkin) : null;
                if (sel != null && !sel.IsActiveLight && !sel.IsActiveDark)
                {
                    string curLightDisplay = GetActiveLightSkinDisplayName();
                    string prompt = string.Format(
                        "当前预览的是「{0}」，但小狼毫正在使用的默认皮肤仍是「{1}」。\n\n是否将「{0}」设为当前启用皮肤并部署？\n\n• 是：切换为「{0}」并部署\n• 否：保持「{1}」，仅保存其他改动并部署",
                        sel.DisplayName, curLightDisplay);
                    MessageBoxResult res = MessageBox.Show(
                        this,
                        prompt,
                        "应用当前预览皮肤",
                        MessageBoxButton.YesNoCancel,
                        MessageBoxImage.Question);
                    if (res == MessageBoxResult.Cancel) return;
                    if (res == MessageBoxResult.Yes)
                    {
                        _activeLightSkin = sel.Id;
                        RefreshActiveSkinBadges();
                        UpdateSkinActionButtons();
                        switchedSkinName = sel.DisplayName;
                    }
                }
            }

            if (!IsAnyDirty && switchedSkinName == null)
            {
                TriggerDeployAsync("未检测到文件改动，正在重新部署小狼毫...");
                return;
            }
            try
            {
                SaveDirtyFiles(switchedSkinName != null);
            }
            catch (Exception ex)
            {
                if (switchedSkinName != null)
                {
                    _activeLightSkin = prevLight;
                    RefreshActiveSkinBadges();
                    UpdateSkinActionButtons();
                }
                SetStatus("保存文件失败：" + ex.Message, Theme.Danger);
                return;
            }
            TriggerDeployAsync(switchedSkinName != null
                ? ("已切换启用皮肤为「" + switchedSkinName + "」，正在重新部署小狼毫...")
                : "已保存文件，正在重新部署小狼毫...");
        }

        private void SetDeployControlsEnabled(bool enabled)
        {
            _btnSaveDeploy.IsEnabled = enabled;
            if (_chkNotify != null) _chkNotify.IsEnabled = enabled;
            if (_chkTray != null) _chkTray.IsEnabled = enabled;
            if (_btnApplyStyle != null) _btnApplyStyle.IsEnabled = enabled;
            if (!enabled)
            {
                if (_btnApplySkin != null) _btnApplySkin.IsEnabled = false;
                if (_btnSetDarkSkin != null) _btnSetDarkSkin.IsEnabled = false;
                if (_btnClearDarkSkin != null) _btnClearDarkSkin.IsEnabled = false;
            }
            else
            {
                UpdateSkinActionButtons();
            }
        }

        private void TriggerDeployAsync(string busyMsg)
        {
            if (RimePaths.IsDeploying)
            {
                SetStatus("正在部署中，请稍候...", Theme.Accent);
                return;
            }
            SetDeployControlsEnabled(false);
            SetStatus(busyMsg, Theme.Accent);

            RimePaths.QueueDeploy(delegate(bool ok, string err)
            {
                if (!Dispatcher.HasShutdownStarted && !Dispatcher.HasShutdownFinished)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (ok)
                        {
                            Theme.Refresh();
                            if (_ownerBar != null) _ownerBar.SyncToggleDisplayFromConfig(false);
                            else WolfffIpc.Signal(WolfffIpc.ReloadBarEvent);
                        }
                        if (!IsLoaded) return;
                        SetDeployControlsEnabled(true);
                        SetStatus(ok ? "✓ 已保存并完成重新部署，现在即可打字生效" : ("部署失败：" + err),
                            ok ? Theme.Success : Theme.Danger);
                    }));
                }
            });
        }

        internal void UpdateDirtyIndicators()
        {
            if (_btnSaveDeploy == null) return;
            bool inputDirty = _inputDirty;
            bool phrasesDirty = _phrasesDirty || _phrasePending || HasPendingRowPositionEdit();
            bool kaomojiDirty = _kaomojiDirty;
            bool skinsDirty = _skinsDirty || _skinEditorDirty || _styleDirty;
            bool any = inputDirty || phrasesDirty || kaomojiDirty || skinsDirty;
            if (_ipcDirtyEvent != null)
            {
                try
                {
                    if (any) _ipcDirtyEvent.Set();
                    else _ipcDirtyEvent.Reset();
                }
                catch { }
            }

            if (_navInput != null) _navInput.Content = inputDirty ? "输入配置 •" : "输入配置";
            if (_navPhrases != null) _navPhrases.Content = phrasesDirty ? "快捷词汇 •" : "快捷词汇";
            if (_navKaomoji != null) _navKaomoji.Content = kaomojiDirty ? "颜文字联想 •" : "颜文字联想";
            if (_navSkins != null) _navSkins.Content = skinsDirty ? "外观皮肤 •" : "外观皮肤";

            _btnSaveDeploy.Content = any ? "保存并重新部署 *" : "保存并重新部署";
            if (any)
            {
                List<string> sections = new List<string>();
                if (inputDirty) sections.Add("输入配置");
                if (phrasesDirty) sections.Add("快捷词汇");
                if (kaomojiDirty) sections.Add("颜文字联想");
                if (skinsDirty) sections.Add("外观皮肤");
                _btnSaveDeploy.ToolTip = "待保存并部署：" + string.Join("、", sections.ToArray());
            }
            else
            {
                _btnSaveDeploy.ToolTip = "当前没有未保存的修改；点击将直接重新部署小狼毫";
            }
        }

        private void SetStatus(string msg, Brush brush)
        {
            _statusLabel.Text = msg;
            _statusLabel.Foreground = brush;
            UpdateDirtyIndicators();
        }

        private void SwitchTab(int index)
        {
            try
            {
                if (index == 0 && _phraseGrid == null) _phraseFile = new ConfigFile(RimePaths.GetPhrasesFile());
                if (index == 1 && _kaomojiGrid == null) _kaomojiFile = new ConfigFile(RimePaths.GetKaomojiFile());
            }
            catch (Exception ex)
            {
                SetStatus("读取词表失败：" + ex.Message, Theme.Danger);
                return;
            }
            if (index == 0 && _phraseGrid == null)
            {
                _tabPhrasesPanel.Children.Add(BuildPhrasesTab());
                LoadPhraseData();
            }
            if (index == 1 && _kaomojiGrid == null)
            {
                _tabKaomojiPanel.Children.Add(BuildKaomojiTab());
                LoadKaomojiData();
            }
            if (index == 2 && _imeSkins == null) BuildAppearance();
            _tabInputPanel.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;
            StyleNavTab(_navInput, index == 4);
            _tabPhrasesPanel.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
            _tabKaomojiPanel.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
            _tabSkinsPanel.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
            _tabSettingsPanel.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;

            StyleNavTab(_navPhrases, index == 0);
            StyleNavTab(_navKaomoji, index == 1);
            StyleNavTab(_navSkins, index == 2);
            StyleNavTab(_navSettings, index == 3);
        }

        private static void StyleNavTab(Button btn, bool active)
        {
            if (btn == null) return;
            PageUi.SetSelected(btn, active);
        }

        private bool ShowModalDialog(string title, UIElement content, string accept, Func<bool> validate,
            double width = 440, double height = double.NaN, bool allowResize = false, UIElement footerLeft = null)
        {
            var dlg = new Window
            {
                Title = title,
                Owner = this,
                Icon = Icon,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false,
                ResizeMode = allowResize ? ResizeMode.CanResizeWithGrip : ResizeMode.NoResize,
                SizeToContent = double.IsNaN(height) ? SizeToContent.Height : SizeToContent.Manual,
                Width = width,
                FontFamily = FontFamily,
                FontSize = 15.5,
                Background = Theme.BgMain,
                Foreground = Theme.TextPrimary
            };
            if (!double.IsNaN(height)) dlg.Height = height;
            if (_themeResources != null) dlg.Resources.MergedDictionaries.Add(_themeResources);

            var body = new Grid { Margin = new Thickness(16) };
            body.RowDefinitions.Add(new RowDefinition { Height = double.IsNaN(height) ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
            body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(content, 0);
            body.Children.Add(content);

            var footer = new DockPanel { Margin = new Thickness(0, 12, 0, 0), LastChildFill = footerLeft != null };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            Button cancel = CreateSecondaryButton("取消", delegate { dlg.DialogResult = false; });
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0, 0, 8, 0);
            buttons.Children.Add(cancel);
            Button ok = CreatePrimaryButton(accept, delegate { if (validate == null || validate()) dlg.DialogResult = true; });
            ok.IsDefault = double.IsNaN(height);
            buttons.Children.Add(ok);
            DockPanel.SetDock(buttons, Dock.Right);
            footer.Children.Add(buttons);
            if (footerLeft != null) footer.Children.Add(footerLeft);
            Grid.SetRow(footer, 1);
            body.Children.Add(footer);

            dlg.Content = body;
            try { return dlg.ShowDialog() == true; }
            finally
            {
                if (_themeResources != null) dlg.Resources.MergedDictionaries.Remove(_themeResources);
            }
        }

        private static Button CreateNavTab(string text, Action onClick)
        {
            Button btn = CreateRoleButton(text, "NavTab", new Thickness(12, 6, 12, 6), onClick);
            btn.FontSize = 15.5;
            btn.Margin = new Thickness(4, 0, 0, 0);
            return btn;
        }

        private static void AddFieldLabel(Grid g, string text, int col)
        {
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 14.5,
                Foreground = Theme.TextMuted,
                Margin = new Thickness(2, 0, 0, 4)
            };
            Grid.SetRow(tb, 0);
            Grid.SetColumn(tb, col);
            g.Children.Add(tb);
        }

        private static TextBox CreateStyledTextBox(string placeholder, double width)
        {
            TextBox tb = new TextBox
            {
                FontSize = 15.5,
                Padding = new Thickness(8, 5, 8, 5),
                VerticalContentAlignment = VerticalAlignment.Center,
                ToolTip = placeholder,
                Tag = placeholder ?? ""
            };
            if (width > 0) tb.Width = width;
            return tb;
        }

        private static DataGridTextColumn CreateTextColumn(string header, string path, DataGridLength width)
        {
            Style es = new Style(typeof(TextBlock));
            es.Setters.Add(new Setter(FrameworkElement.MarginProperty, new Thickness(10, 0, 10, 0)));
            es.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center));
            return new DataGridTextColumn
            {
                Header = header,
                Binding = new Binding(path),
                Width = width,
                ElementStyle = es
            };
        }

        private static DataGrid CreateStyledDataGrid()
        {
            DataGrid dg = new DataGrid
            {
                AutoGenerateColumns = false,
                CanUserAddRows = false,
                CanUserDeleteRows = false,
                IsReadOnly = true,
                SelectionMode = DataGridSelectionMode.Single,
                SelectionUnit = DataGridSelectionUnit.FullRow,
                HeadersVisibility = DataGridHeadersVisibility.Column,
                GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
                HorizontalGridLinesBrush = Theme.Divider,
                BorderThickness = new Thickness(0),
                Background = Theme.BgWhite,
                RowBackground = Theme.BgWhite,
                AlternatingRowBackground = Theme.BgCard,
                Foreground = Theme.TextPrimary,
                FontSize = 15.5,
                MinRowHeight = 38
            };

            Style colHdrStyle = new Style(typeof(DataGridColumnHeader));
            colHdrStyle.Setters.Add(new Setter(Control.BackgroundProperty, new DynamicResourceExtension("GridHeaderBg")));
            colHdrStyle.Setters.Add(new Setter(Control.ForegroundProperty, new DynamicResourceExtension("GridHeaderFg")));
            colHdrStyle.Setters.Add(new Setter(Control.FontWeightProperty, FontWeights.SemiBold));
            colHdrStyle.Setters.Add(new Setter(Control.FontSizeProperty, 14.5));
            colHdrStyle.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(10, 7, 10, 7)));
            colHdrStyle.Setters.Add(new Setter(Control.BorderBrushProperty, new DynamicResourceExtension("GridHeaderBorder")));
            colHdrStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new DynamicResourceExtension("GridHeaderEdge")));
            dg.ColumnHeaderStyle = colHdrStyle;

            Style cellStyle = new Style(typeof(DataGridCell));
            cellStyle.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
            cellStyle.Setters.Add(new Setter(Control.VerticalContentAlignmentProperty, VerticalAlignment.Center));
            var hover = new DataTrigger {
                Binding = new Binding("IsMouseOver") {
                    RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(DataGridRow), 1)
                }, Value = true
            };
            hover.Setters.Add(new Setter(Control.BackgroundProperty, Theme.HoverFill));
            cellStyle.Triggers.Add(hover);
            Trigger selTrig = new Trigger { Property = DataGridCell.IsSelectedProperty, Value = true };
            selTrig.Setters.Add(new Setter(Control.BackgroundProperty, Theme.HoverFill));
            selTrig.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0, 0, 0, 1)));
            selTrig.Setters.Add(new Setter(Control.BorderBrushProperty, Theme.ActiveBorder));
            selTrig.Setters.Add(new Setter(Control.ForegroundProperty, Theme.TextStrong));
            cellStyle.Triggers.Add(selTrig);
            dg.CellStyle = cellStyle;
            return dg;
        }

        private static Button CreateRoleButton(string text, string role, Thickness padding, Action onClick)
        {
            Button btn = new Button
            {
                Content = text,
                FontSize = 15.5,
                Padding = padding
            };
            PageUi.SetRole(btn, role);
            btn.SetResourceReference(FrameworkElement.StyleProperty, "PageButtonStyle");
            btn.Click += delegate { if (onClick != null) onClick(); };
            return btn;
        }

        private static Button CreatePrimaryButton(string text, Action onClick)
        {
            return CreateRoleButton(text, "Primary", new Thickness(14, 6, 14, 6), onClick);
        }

        private static Button CreateSecondaryButton(string text, Action onClick)
        {
            return CreateRoleButton(text, "Secondary", new Thickness(11, 6, 11, 6), onClick);
        }

        private static Button CreateDangerButton(string text, Action onClick)
        {
            return CreateRoleButton(text, "Danger", new Thickness(11, 6, 11, 6), onClick);
        }
    }
}

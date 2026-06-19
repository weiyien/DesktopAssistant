using DesktopAssistant.Models;
using DesktopAssistant.Services;
using DesktopAssistant.ViewModels;
using DesktopAssistant.Views;
using Hardcodet.Wpf.TaskbarNotification;
using System.Collections.ObjectModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace DesktopAssistant;

public partial class App : Application
{
    private TaskbarIcon? _notifyIcon;
    private MainViewModel? _mainViewModel;
    private ObservableCollection<FenceWindow> _fenceWindows = new();
    private TodoWidget? _todoWidget;
    private SettingsWindow? _settingsWindow;
    private DispatcherTimer? _themeTimer;
    private bool _isDarkTheme;
    private DesktopWatcherService? _watcher;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // 注意：XAML 中 Startup="Application_Startup" 会自动调用
        // 这里不再手动调用，避免重复初始化
    }

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        // 全局异常捕获 - 必须最先注册
        SetupGlobalExceptionHandlers();

        try
        {
            LogService.Info("===== 应用启动 =====");
            LogService.Info($"当前工作目录: {Environment.CurrentDirectory}");

            LogService.Info("初始化 MainViewModel...");
            _mainViewModel = new MainViewModel();
            LogService.Info($"MainViewModel 已就绪 (Fences={_mainViewModel.Fences.Count}, Todos={_mainViewModel.Todos.Count})");

            LogService.Info("初始化系统托盘图标...");
            InitializeTrayIcon();

            // 初始化主题
            LogService.Info("初始化主题...");
            ApplyTheme(_mainViewModel._appData.Theme);
            StartThemeTimer();

            LogService.Info("初始化分区窗口...");
            
            // 应用隐藏桌面图标设置
            if (_mainViewModel?._appData.HideDesktopIcons == true)
            {
                LogService.Info("应用启动时隐藏桌面图标...");
                DesktopIconService.SetDesktopIconsVisible(false);
            }
            
            InitializeFenceWindows();

            // 启动桌面文件实时监控
            LogService.Info("启动桌面文件实时监控服务...");
            _watcher = DesktopWatcherService.Instance;
            _watcher.FileCreated += OnDesktopFileCreated;
            _watcher.FileDeleted += OnDesktopFileDeleted;
            _watcher.FileRenamed += OnDesktopFileRenamed;
            _watcher.Start();

            LogService.Info("初始化待办挂件...");
            InitializeTodoWidget();

            LogService.Info("注册全局热键...");
            RegisterGlobalHotkey();

            LogService.Info("===== 应用启动完成 =====");
        }
        catch (Exception ex)
        {
            LogService.Fatal("启动过程中发生未处理异常", ex);
            ShowFatalError(ex);
        }
    }

    private void SetupGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += (sender, e) =>
        {
            LogService.Fatal("WPF 调度器线程未处理异常", e.Exception);
            e.Handled = true;
            ShowFatalError(e.Exception);
        };

        AppDomain.CurrentDomain.UnhandledException += (sender, e) =>
        {
            if (e.ExceptionObject is Exception ex)
                LogService.Fatal("AppDomain 未处理异常 (IsTerminating=" + e.IsTerminating + ")", ex);
            else
                LogService.Fatal("AppDomain 未处理异常 (非 Exception 对象): " + e.ExceptionObject);
        };
    }

    private static void ShowFatalError(Exception ex)
    {
        var msg = $"应用启动失败！\n\n错误: {ex.Message}\n\n" +
                  $"日志位置: {LogService.LogFilePath}\n\n" +
                  $"详细信息:\n{ex.StackTrace}";
        MessageBox.Show(msg, "桌面助手 - 启动错误", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void Application_Exit(object sender, ExitEventArgs e)
    {
        try
        {
            LogService.Info("应用正在退出，保存数据...");
            _mainViewModel?.SaveData();
            _notifyIcon?.Dispose();
            LogService.Info("===== 应用正常退出 =====");
        }
        catch (Exception ex)
        {
            LogService.Error("退出过程出错", ex);
        }
    }

    private void InitializeTrayIcon()
    {
        try
        {
            _notifyIcon = new TaskbarIcon
            {
                ToolTipText = "桌面助手",
                Icon = IconService.GetDefaultIcon(),
                Visibility = Visibility.Visible
            };

            var contextMenu = new System.Windows.Controls.ContextMenu();

            var showItem = new System.Windows.Controls.MenuItem { Header = "显示主窗口" };
            showItem.Click += (s, e) => ShowMainWindow();
            contextMenu.Items.Add(showItem);

            var fencesItem = new System.Windows.Controls.MenuItem { Header = "显示/隐藏分区" };
            fencesItem.Click += (s, e) => ToggleAllFences();
            contextMenu.Items.Add(fencesItem);

            var todoItem = new System.Windows.Controls.MenuItem { Header = "显示/隐藏待办" };
            todoItem.Click += (s, e) => ToggleTodoWidget();
            contextMenu.Items.Add(todoItem);

            contextMenu.Items.Add(new System.Windows.Controls.Separator());

            var settingsItem = new System.Windows.Controls.MenuItem { Header = "设置" };
            settingsItem.Click += (s, e) => ShowSettings();
            contextMenu.Items.Add(settingsItem);

            contextMenu.Items.Add(new System.Windows.Controls.Separator());

            var topmostItem = new System.Windows.Controls.MenuItem 
            { 
                Header = "常驻最前端", 
                IsCheckable = true,
                IsChecked = _mainViewModel?._appData.IsTopmost ?? true
            };
            topmostItem.Click += (s, e) => ToggleTopmost();
            contextMenu.Items.Add(topmostItem);

            contextMenu.Items.Add(new System.Windows.Controls.Separator());

            var exitItem = new System.Windows.Controls.MenuItem { Header = "退出" };
            exitItem.Click += (s, e) => Shutdown();
            contextMenu.Items.Add(exitItem);

            _notifyIcon.ContextMenu = contextMenu;
            _notifyIcon.TrayMouseDoubleClick += (s, e) => ShowMainWindow();
            LogService.Info("系统托盘图标已初始化");
        }
        catch (Exception ex)
        {
            LogService.Error("系统托盘图标初始化失败", ex);
        }
    }

    private void InitializeFenceWindows()
    {
        if (_mainViewModel == null)
        {
            LogService.Warn("InitializeFenceWindows: _mainViewModel 为空，跳过");
            return;
        }

        int created = 0, failed = 0;
        foreach (var fence in _mainViewModel.Fences)
        {
            try
            {
                var fenceWindow = new FenceWindow(fence, _mainViewModel);
                fenceWindow.Topmost = _mainViewModel._appData.IsTopmost;
                fenceWindow.Show();
                _fenceWindows.Add(fenceWindow);
                created++;
            }
            catch (Exception ex)
            {
                failed++;
                LogService.Error($"创建分区窗口失败: {fence.Name}", ex);
            }
        }
        LogService.Info($"分区窗口初始化完成: 成功 {created} 个，失败 {failed} 个");

        AutoArrangeFences();
    }

    private void InitializeTodoWidget()
    {
        if (_mainViewModel == null)
        {
            LogService.Warn("InitializeTodoWidget: _mainViewModel 为空，跳过");
            return;
        }

        try
        {
            var appData = _mainViewModel._appData;
            var workArea = SystemParameters.WorkArea;
            
            double left = appData.TodoWidgetLeft;
            double top = appData.TodoWidgetTop;
            
            if (appData.IsFirstRun || (left == 100 && top == 100))
            {
                double widgetWidth = 280;
                double widgetHeight = 400;
                left = workArea.Right - widgetWidth - 20;
                top = workArea.Bottom - widgetHeight - 20;
                appData.TodoWidgetLeft = left;
                appData.TodoWidgetTop = top;
            }
            
            LogService.Info($"创建待办挂件: Left={left}, Top={top}");
            _todoWidget = new TodoWidget(_mainViewModel, left, top);
            _todoWidget.Topmost = appData.IsTopmost;
            _todoWidget.Show();
            LogService.Info("待办挂件已显示");

            AutoArrangeFences();
        }
        catch (Exception ex)
        {
            LogService.Error("待办挂件初始化失败", ex);
        }
    }

    public void ShowMainWindow()
    {
        foreach (var fence in _fenceWindows)
        {
            fence.Show();
            fence.Activate();
        }

        _todoWidget?.Show();
        _todoWidget?.Activate();
    }

    public void HideMainWindow()
    {
        foreach (var fence in _fenceWindows)
        {
            fence.Hide();
        }

        _todoWidget?.Hide();
    }

    private void ToggleAllFences()
    {
        if (_mainViewModel == null) return;

        var anyVisible = _fenceWindows.Any(w => w.IsVisible);

        foreach (var fence in _mainViewModel.Fences)
        {
            fence.IsVisible = !anyVisible;
        }

        if (anyVisible)
        {
            foreach (var window in _fenceWindows)
            {
                window.Hide();
            }
        }
        else
        {
            foreach (var window in _fenceWindows)
            {
                window.Show();
            }
        }

        _mainViewModel.SaveData();
    }

    private void ToggleTodoWidget()
    {
        if (_todoWidget == null) return;

        if (_todoWidget.IsVisible)
        {
            _todoWidget.Hide();
        }
        else
        {
            _todoWidget.Show();
            _todoWidget.Activate();
        }
    }

    private void ShowSettings()
    {
        if (_settingsWindow == null || !_settingsWindow.IsLoaded)
        {
            _settingsWindow = new SettingsWindow(_mainViewModel!);
            _settingsWindow.Closed += (s, e) => { _settingsWindow = null; };
            _settingsWindow.Show();
        }
        else
        {
            _settingsWindow.Activate();
        }
    }

    private HwndSource? _hotkeySource;

    private void RegisterGlobalHotkey()
    {
        try
        {
            // 使用 HwndSource 创建一个消息专用窗口，避免用 new Window() 的方式
            var parameters = new HwndSourceParameters("DesktopAssistantHotkeyWindow")
            {
                WindowStyle = 0,
                Width = 0,
                Height = 0,
                PositionX = 0,
                PositionY = 0,
                HwndSourceHook = HwndHook
            };
            _hotkeySource = new HwndSource(parameters);

            var hwnd = _hotkeySource.Handle;
            var success = RegisterHotKey(hwnd, 1, MOD_SHIFT | MOD_WIN, VK_D);

            if (success)
            {
                LogService.Info("全局热键注册成功 (Win+Shift+D)");
            }
            else
            {
                var error = Marshal.GetLastWin32Error();
                LogService.Warn($"全局热键注册失败 (Win+Shift+D), 错误码: {error}，可能被其他程序占用");
            }
        }
        catch (Exception ex)
        {
            LogService.Error("全局热键注册过程中发生异常", ex);
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    private const uint MOD_ALT = 0x0001;
    private const uint MOD_CONTROL = 0x0002;
    private const uint MOD_SHIFT = 0x0004;
    private const uint MOD_WIN = 0x0008;
    private const uint VK_D = 0x44;

    private IntPtr HwndHook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        const int WM_HOTKEY = 0x0312;

        if (msg == WM_HOTKEY)
        {
            var id = wParam.ToInt32();
            if (id == 1)
            {
                ToggleAllFences();
                handled = true;
            }
        }

        return IntPtr.Zero;
    }

    public void RefreshFenceWindows()
    {
        foreach (var fenceWindow in _fenceWindows)
        {
            fenceWindow.RefreshDisplay();
        }
        LogService.Info("分区窗口显示已刷新");
    }

    public void RefreshAllOpacities()
    {
        foreach (var fenceWindow in _fenceWindows)
        {
            fenceWindow.RefreshOpacity();
        }
        _todoWidget?.RefreshOpacity();
        LogService.Info("所有窗口透明度已刷新");
    }

    public void RefreshAllDisplays()
    {
        foreach (var fenceWindow in _fenceWindows)
        {
            fenceWindow.RefreshDisplay();
        }
        _todoWidget?.RefreshTheme();
        LogService.Info("所有窗口显示已刷新");
    }

    public void ApplyTheme(ThemeMode theme)
    {
        try
        {
            if (theme == ThemeMode.Auto)
            {
                var now = DateTime.Now;
                var startHour = _mainViewModel?._appData.AutoDarkStartHour ?? 18;
                var endHour = _mainViewModel?._appData.AutoDarkEndHour ?? 7;
                _isDarkTheme = now.Hour >= startHour || now.Hour < endHour;
            }
            else
            {
                _isDarkTheme = theme == ThemeMode.Dark;
            }

            var app = Current as App;
            if (app == null) return;

            var resources = app.Resources;
            var merged = resources.MergedDictionaries;

            // 清除现有主题字典
            for (int i = merged.Count - 1; i >= 0; i--)
            {
                var keys = new List<string>();
                foreach (var key in merged[i].Keys)
                {
                    if (key is string s) keys.Add(s);
                }
                if (keys.Contains("BgColor") || keys.Contains("DarkBgColor"))
                {
                    merged.RemoveAt(i);
                }
            }

            // 添加主题
            var themeDict = new ResourceDictionary();
            if (_isDarkTheme)
            {
                // macOS 夜间模式颜色
                themeDict.Add("DarkBgColor", Color.FromArgb(255, 28, 28, 30));
                themeDict["BgColor"] = Color.FromArgb(255, 28, 28, 30);
                themeDict["BgSecondaryColor"] = Color.FromArgb(255, 44, 44, 46);
                themeDict["BgTertiaryColor"] = Color.FromArgb(255, 58, 58, 60);
                themeDict["TextColor"] = Color.FromArgb(255, 255, 255, 255);
                themeDict["TextSecondaryColor"] = Color.FromArgb(255, 191, 191, 197);
                themeDict["TextMutedColor"] = Color.FromArgb(255, 142, 142, 147);
                themeDict["BorderColor"] = Color.FromArgb(255, 84, 84, 88);
                themeDict["ShadowColor"] = Color.FromArgb(0, 0, 0, 0);
                themeDict["HoverColor"] = Color.FromArgb(255, 58, 58, 60);
                themeDict["SelectedColor"] = Color.FromArgb(255, 58, 74, 106);
                themeDict["AccentColor"] = Color.FromArgb(255, 10, 132, 255);

                themeDict["BgBrush"] = new SolidColorBrush((Color)themeDict["BgColor"]);
                themeDict["BgSecondaryBrush"] = new SolidColorBrush((Color)themeDict["BgSecondaryColor"]);
                themeDict["BgTertiaryBrush"] = new SolidColorBrush((Color)themeDict["BgTertiaryColor"]);
                themeDict["TextBrush"] = new SolidColorBrush((Color)themeDict["TextColor"]);
                themeDict["TextSecondaryBrush"] = new SolidColorBrush((Color)themeDict["TextSecondaryColor"]);
                themeDict["TextMutedBrush"] = new SolidColorBrush((Color)themeDict["TextMutedColor"]);
                themeDict["BorderBrush"] = new SolidColorBrush((Color)themeDict["BorderColor"]);
                themeDict["HoverBrush"] = new SolidColorBrush((Color)themeDict["HoverColor"]);
                themeDict["SelectedBrush"] = new SolidColorBrush((Color)themeDict["SelectedColor"]);
                themeDict["AccentBrush"] = new SolidColorBrush((Color)themeDict["AccentColor"]);
                themeDict["CardShadow"] = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Color = (Color)themeDict["ShadowColor"], Opacity = 0.5 };

                themeDict["CategoryFolderBrush"] = new SolidColorBrush(Color.FromRgb(72, 142, 249));
                themeDict["CategoryDocBrush"] = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                themeDict["CategoryAppBrush"] = new SolidColorBrush(Color.FromRgb(255, 152, 0));
                themeDict["CategoryRecentBrush"] = new SolidColorBrush(Color.FromRgb(189, 16, 224));

                // macOS 夜间主题
                themeDict["MacBgBrush"] = new SolidColorBrush(Color.FromRgb(36, 36, 38));
                themeDict["MacBorderBrush"] = new SolidColorBrush(Color.FromRgb(62, 62, 65));
                themeDict["MacSidebarBrush"] = new SolidColorBrush(Color.FromRgb(42, 42, 44));
                themeDict["MacCardBrush"] = new SolidColorBrush(Color.FromRgb(46, 46, 48));
                themeDict["MacToolbarBrush"] = new SolidColorBrush(Color.FromRgb(36, 36, 38));
                themeDict["MacTextBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                themeDict["MacTextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(174, 174, 178));
                themeDict["MacTextMutedBrush"] = new SolidColorBrush(Color.FromRgb(134, 134, 139));
                themeDict["MacHoverBrush"] = new SolidColorBrush(Color.FromRgb(58, 58, 60));
                themeDict["MacSelectedBrush"] = new SolidColorBrush(Color.FromRgb(58, 74, 106));
                themeDict["MacInputBrush"] = new SolidColorBrush(Color.FromRgb(28, 28, 30));
                themeDict["MacAccentBrush"] = new SolidColorBrush(Color.FromRgb(10, 132, 255));
                themeDict["MacDangerBrush"] = new SolidColorBrush(Color.FromRgb(255, 69, 58));
                themeDict["MacSuccessBrush"] = new SolidColorBrush(Color.FromRgb(50, 215, 75));
            }
            else
            {
                // macOS 日间模式颜色
                themeDict["BgColor"] = Color.FromArgb(255, 255, 255, 255);
                themeDict["BgSecondaryColor"] = Color.FromArgb(255, 250, 250, 250);
                themeDict["BgTertiaryColor"] = Color.FromArgb(255, 245, 245, 245);
                themeDict["TextColor"] = Color.FromArgb(255, 31, 31, 31);
                themeDict["TextSecondaryColor"] = Color.FromArgb(255, 102, 102, 102);
                themeDict["TextMutedColor"] = Color.FromArgb(255, 153, 153, 153);
                themeDict["BorderColor"] = Color.FromArgb(255, 238, 238, 238);
                themeDict["ShadowColor"] = Color.FromArgb(26, 0, 0, 0);
                themeDict["HoverColor"] = Color.FromArgb(255, 247, 247, 247);
                themeDict["SelectedColor"] = Color.FromArgb(255, 238, 243, 255);
                themeDict["AccentColor"] = Color.FromArgb(255, 74, 144, 226);

                themeDict["BgBrush"] = new SolidColorBrush((Color)themeDict["BgColor"]);
                themeDict["BgSecondaryBrush"] = new SolidColorBrush((Color)themeDict["BgSecondaryColor"]);
                themeDict["BgTertiaryBrush"] = new SolidColorBrush((Color)themeDict["BgTertiaryColor"]);
                themeDict["TextBrush"] = new SolidColorBrush((Color)themeDict["TextColor"]);
                themeDict["TextSecondaryBrush"] = new SolidColorBrush((Color)themeDict["TextSecondaryColor"]);
                themeDict["TextMutedBrush"] = new SolidColorBrush((Color)themeDict["TextMutedColor"]);
                themeDict["BorderBrush"] = new SolidColorBrush((Color)themeDict["BorderColor"]);
                themeDict["HoverBrush"] = new SolidColorBrush((Color)themeDict["HoverColor"]);
                themeDict["SelectedBrush"] = new SolidColorBrush((Color)themeDict["SelectedColor"]);
                themeDict["AccentBrush"] = new SolidColorBrush((Color)themeDict["AccentColor"]);
                themeDict["CardShadow"] = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Color = (Color)themeDict["ShadowColor"], Opacity = 0.18 };

                themeDict["CategoryFolderBrush"] = new SolidColorBrush(Color.FromRgb(72, 142, 249));
                themeDict["CategoryDocBrush"] = new SolidColorBrush(Color.FromRgb(76, 175, 80));
                themeDict["CategoryAppBrush"] = new SolidColorBrush(Color.FromRgb(255, 152, 0));
                themeDict["CategoryRecentBrush"] = new SolidColorBrush(Color.FromRgb(189, 16, 224));

                // macOS 日间主题
                themeDict["MacBgBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                themeDict["MacBorderBrush"] = new SolidColorBrush(Color.FromRgb(209, 209, 214));
                themeDict["MacSidebarBrush"] = new SolidColorBrush(Color.FromRgb(245, 245, 247));
                themeDict["MacCardBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                themeDict["MacToolbarBrush"] = new SolidColorBrush(Color.FromRgb(250, 250, 250));
                themeDict["MacTextBrush"] = new SolidColorBrush(Color.FromRgb(29, 29, 31));
                themeDict["MacTextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(134, 134, 139));
                themeDict["MacTextMutedBrush"] = new SolidColorBrush(Color.FromRgb(134, 134, 139));
                themeDict["MacHoverBrush"] = new SolidColorBrush(Color.FromRgb(232, 232, 237));
                themeDict["MacSelectedBrush"] = new SolidColorBrush(Color.FromRgb(209, 213, 223));
                themeDict["MacInputBrush"] = new SolidColorBrush(Color.FromRgb(255, 255, 255));
                themeDict["MacAccentBrush"] = new SolidColorBrush(Color.FromRgb(0, 122, 255));
                themeDict["MacDangerBrush"] = new SolidColorBrush(Color.FromRgb(255, 59, 48));
                themeDict["MacSuccessBrush"] = new SolidColorBrush(Color.FromRgb(52, 199, 89));
            }

            merged.Insert(0, themeDict);

            // 刷新所有窗口
            foreach (var fw in _fenceWindows) fw?.RefreshTheme();
            _todoWidget?.RefreshTheme();
            _settingsWindow?.RefreshTheme();

            LogService.Info($"主题已切换: {(_isDarkTheme ? "夜间" : "日间")}");
        }
        catch (Exception ex)
        {
            LogService.Error("主题切换失败", ex);
        }
    }

    public void StartThemeTimer()
    {
        if (_themeTimer != null) return;

        _themeTimer = new DispatcherTimer();
        _themeTimer.Interval = TimeSpan.FromMinutes(1);
        _themeTimer.Tick += (s, e) =>
        {
            if (_mainViewModel?._appData.Theme == ThemeMode.Auto)
            {
                ApplyTheme(ThemeMode.Auto);
            }
        };
        _themeTimer.Start();
    }

    public void AddRecentFile(string filePath)
    {
        try
        {
            var appData = _mainViewModel?._appData;
            if (appData == null || string.IsNullOrEmpty(filePath)) return;

            var existing = appData.RecentFiles.FirstOrDefault(f => f.FilePath == filePath);
            if (existing != null)
            {
                existing.LastUsed = DateTime.Now;
                existing.UseCount++;
            }
            else
            {
                appData.RecentFiles.Insert(0, new RecentFileItem
                {
                    FilePath = filePath,
                    LastUsed = DateTime.Now,
                    UseCount = 1
                });
            }

            // 最多保留 50 个
            if (appData.RecentFiles.Count > 50)
            {
                appData.RecentFiles.RemoveAt(appData.RecentFiles.Count - 1);
            }

            _mainViewModel?.UpdateRecentFenceFiles();
            _mainViewModel?.SaveData();

            RefreshFenceWindows();
        }
        catch (Exception ex)
        {
            LogService.Error("添加最近使用文件失败", ex);
        }
    }

    private void ToggleTopmost()
    {
        if (_mainViewModel == null) return;

        _mainViewModel._appData.IsTopmost = !_mainViewModel._appData.IsTopmost;
        _mainViewModel.SaveData();

        foreach (var fenceWindow in _fenceWindows)
        {
            fenceWindow.Topmost = _mainViewModel._appData.IsTopmost;
        }
        _todoWidget?.SetTopmost(_mainViewModel._appData.IsTopmost);
        _settingsWindow?.SetTopmost(_mainViewModel._appData.IsTopmost);

        LogService.Info($"常驻最前端: {_mainViewModel._appData.IsTopmost}");
    }

    private void OnDesktopFileCreated(string path)
    {
        if (_mainViewModel == null) return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            var fence = _mainViewModel.GetFenceService().FindMatchingFence(path, _mainViewModel.Fences);
            if (fence != null && !fence.FilePaths.Contains(path))
            {
                _mainViewModel.AddFileToFence(fence, path);
                RefreshFenceWindows();
                LogService.Info($"桌面新建文件已同步到分区: {path} -> {fence.Name}");
            }
        });
    }

    private void OnDesktopFileDeleted(string path)
    {
        if (_mainViewModel == null) return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            bool updated = false;
            foreach (var fence in _mainViewModel.Fences)
            {
                if (fence.FilePaths.Contains(path))
                {
                    fence.FilePaths.Remove(path);
                    updated = true;
                    LogService.Info($"桌面文件已从分区移除: {path} <- {fence.Name}");
                }
            }

            if (updated)
            {
                _mainViewModel.SaveData();
                RefreshFenceWindows();
            }
        });
    }

    private void OnDesktopFileRenamed(string oldPath, string newPath)
    {
        if (_mainViewModel == null) return;

        Application.Current.Dispatcher.Invoke(() =>
        {
            bool updated = false;
            foreach (var fence in _mainViewModel.Fences)
            {
                int idx = fence.FilePaths.IndexOf(oldPath);
                if (idx >= 0)
                {
                    fence.FilePaths[idx] = newPath;
                    updated = true;
                    LogService.Info($"桌面文件重命名已同步: {oldPath} -> {newPath} (分区 {fence.Name})");
                }
            }

            // 新路径也可能匹配其他分区
            var matchingFence = _mainViewModel.GetFenceService().FindMatchingFence(newPath, _mainViewModel.Fences);
            if (matchingFence != null && !matchingFence.FilePaths.Contains(newPath))
            {
                _mainViewModel.AddFileToFence(matchingFence, newPath);
                updated = true;
                LogService.Info($"新路径文件匹配新分区: {newPath} -> {matchingFence.Name}");
            }

            if (updated)
            {
                RefreshFenceWindows();
            }
        });
    }

    public void AutoArrangeFences()
    {
        try
        {
            var visibleFences = _fenceWindows.Where(f => f.IsVisible).ToList();
            if (visibleFences.Count == 0 && (_todoWidget == null || !_todoWidget.IsVisible)) return;

            var screenL = SystemParameters.WorkArea.Left;
            var screenT = SystemParameters.WorkArea.Top;
            var screenW = SystemParameters.WorkArea.Width;

            double gap = 10;
            double startY = screenT + gap;
            double currentX = screenW - gap;

            var allWindows = new List<(Window Window, double Width)>();

            foreach (var fence in visibleFences)
            {
                allWindows.Add((fence, fence.Width));
            }

            if (_todoWidget != null && _todoWidget.IsVisible)
            {
                allWindows.Add((_todoWidget, _todoWidget.Width));
            }

            allWindows.Reverse();

            foreach (var (window, width) in allWindows)
            {
                currentX -= width + gap;
                
                if (currentX < screenL + gap)
                {
                    currentX = screenW - gap - width;
                }

                window.Left = currentX;
                window.Top = startY;

                if (window is FenceWindow fenceWindow)
                {
                    var model = fenceWindow.DataContext as Fence;
                    if (model != null)
                    {
                        model.Left = fenceWindow.Left;
                        model.Top = fenceWindow.Top;
                    }
                }
                else if (window == _todoWidget && _mainViewModel != null)
                {
                    _mainViewModel._appData.TodoWidgetLeft = _todoWidget.Left;
                    _mainViewModel._appData.TodoWidgetTop = _todoWidget.Top;
                }
            }

            _mainViewModel?.SaveData();
            LogService.Info("自动排列完成");
        }
        catch (Exception ex)
        {
            LogService.Error("自动排列失败", ex);
        }
    }
}

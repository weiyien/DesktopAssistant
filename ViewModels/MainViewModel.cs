using DesktopAssistant.Helpers;
using DesktopAssistant.Models;
using DesktopAssistant.Services;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace DesktopAssistant.ViewModels;

public class MainViewModel : ViewModelBase
{
    private readonly StorageService _storageService;
    private readonly AutoStartService _autoStartService;
    private readonly FenceService _fenceService;

    private ObservableCollection<TodoItem> _todos = new();
    private ObservableCollection<Fence> _fences = new();
    private string _newTodoText = string.Empty;
    private bool _autoStartEnabled;
    public AppData _appData;

    public MainViewModel()
    {
        LogService.Info("MainViewModel 构造开始...");

        _storageService = new StorageService();
        _autoStartService = new AutoStartService();
        _fenceService = new FenceService();

        LogService.Info("调用 StorageService.Load() 加载数据...");
        _appData = _storageService.Load();

        Todos = _appData.Todos;
        Fences = _appData.Fences;
        AutoStartEnabled = _appData.AutoStartEnabled;

        LogService.Info($"数据加载完成 - Fences: {Fences.Count}, Todos: {Todos.Count}, AutoStartEnabled: {AutoStartEnabled}");

        if (_appData.IsFirstRun)
        {
            LogService.Info("首次运行，初始化默认分区...");
            _fenceService.InitializeDefaultFences(Fences);
            foreach (var fence in Fences)
            {
                fence.IsExpanded = true;
            }
            LogService.Info($"默认分区创建完成，共 {Fences.Count} 个");
            _appData.IsFirstRun = false;
        }

        EnsureRecentFenceExists();

        // 每次启动都执行桌面文件自动收纳（仅首次执行）
        if (!_appData.DesktopOrganized)
        {
            LogService.Info("启动时检查桌面文件自动收纳...");
            _fenceService.AutoOrganizeDesktopFiles(Fences);
            _appData.DesktopOrganized = true;
            SaveData();
        }

        InitializeCommands();
        LogService.Info("MainViewModel 初始化完成");
    }

    #region Properties

    public ObservableCollection<TodoItem> Todos
    {
        get => _todos;
        set => SetField(ref _todos, value);
    }

    public ObservableCollection<Fence> Fences
    {
        get => _fences;
        set => SetField(ref _fences, value);
    }

    public string NewTodoText
    {
        get => _newTodoText;
        set => SetField(ref _newTodoText, value);
    }

    public bool AutoStartEnabled
    {
        get => _autoStartEnabled;
        set
        {
            if (SetField(ref _autoStartEnabled, value))
            {
                _autoStartService.ToggleAutoStart(value);
                _appData.AutoStartEnabled = value;
                SaveData();
            }
        }
    }

    #endregion

    #region Commands

    public ICommand AddTodoCommand { get; private set; } = null!;
    public ICommand ToggleTodoCommand { get; private set; } = null!;
    public ICommand DeleteTodoCommand { get; private set; } = null!;
    public ICommand ExportDataCommand { get; private set; } = null!;
    public ICommand ImportDataCommand { get; private set; } = null!;
    public ICommand ShowWindowCommand { get; private set; } = null!;
    public ICommand HideWindowCommand { get; private set; } = null!;
    public ICommand ExitCommand { get; private set; } = null!;
    public ICommand ToggleFenceVisibilityCommand { get; private set; } = null!;
    public ICommand AddFenceCommand { get; private set; } = null!;
    public ICommand DeleteFenceCommand { get; private set; } = null!;
    public ICommand AddRuleCommand { get; private set; } = null!;
    public ICommand DeleteRuleCommand { get; private set; } = null!;
    public ICommand OpenFileCommand { get; private set; } = null!;
    public ICommand OpenRecentFileCommand { get; private set; } = null!;
    public ICommand ResetConfigCommand { get; private set; } = null!;
    public ICommand RescanDesktopCommand { get; private set; } = null!;
    public ICommand ArchiveDesktopFilesCommand { get; private set; } = null!;

    #endregion

    private void InitializeCommands()
    {
        AddTodoCommand = new RelayCommand(AddTodo);
        ToggleTodoCommand = new RelayCommand(ToggleTodo);
        DeleteTodoCommand = new RelayCommand(DeleteTodo);
        ExportDataCommand = new RelayCommand(ExportData);
        ImportDataCommand = new RelayCommand(ImportData);
        ShowWindowCommand = new RelayCommand(ShowWindow);
        HideWindowCommand = new RelayCommand(HideWindow);
        ExitCommand = new RelayCommand(Exit);
        ToggleFenceVisibilityCommand = new RelayCommand(ToggleFenceVisibility);
        AddFenceCommand = new RelayCommand(AddFence);
        DeleteFenceCommand = new RelayCommand(DeleteFence);
        AddRuleCommand = new RelayCommand(AddRule);
        DeleteRuleCommand = new RelayCommand(DeleteRule);
        OpenFileCommand = new RelayCommand(OpenFile);
        OpenRecentFileCommand = new RelayCommand(OpenRecentFile);
        ResetConfigCommand = new RelayCommand(ResetConfig);
        RescanDesktopCommand = new RelayCommand(RescanDesktop);
        ArchiveDesktopFilesCommand = new RelayCommand(ArchiveDesktopFiles);
    }

    private void AddTodo(object? parameter)
    {
        if (string.IsNullOrWhiteSpace(NewTodoText)) return;

        var todo = new TodoItem
        {
            Title = NewTodoText.Trim(),
            CreatedAt = DateTime.Now
        };

        Todos.Add(todo);
        NewTodoText = string.Empty;
        SaveData();
    }

    private void ToggleTodo(object? parameter)
    {
        if (parameter is TodoItem todo)
        {
            todo.IsCompleted = !todo.IsCompleted;
            SaveData();
        }
    }

    private void DeleteTodo(object? parameter)
    {
        if (parameter is TodoItem todo)
        {
            Todos.Remove(todo);
            SaveData();
        }
    }

    private void ExportData(object? parameter)
    {
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            FileName = $"DesktopAssistant_Backup_{DateTime.Now:yyyyMMdd}.json"
        };

        if (dialog.ShowDialog() == true)
        {
            _storageService.ExportToFile(_appData, dialog.FileName);
            MessageBox.Show("数据导出成功！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void ImportData(object? parameter)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json"
        };

        if (dialog.ShowDialog() == true)
        {
            var importedData = _storageService.ImportFromFile(dialog.FileName);
            if (importedData != null)
            {
                _appData = importedData;
                Todos = _appData.Todos;
                Fences = _appData.Fences;
                AutoStartEnabled = _appData.AutoStartEnabled;
                SaveData();
                MessageBox.Show("数据导入成功！", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show("数据导入失败！", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ShowWindow(object? parameter)
    {
        if (Application.Current is App app)
        {
            app.ShowMainWindow();
        }
    }

    private void HideWindow(object? parameter)
    {
        if (Application.Current is App app)
        {
            app.HideMainWindow();
        }
    }

    private void Exit(object? parameter)
    {
        SaveData();
        Application.Current.Shutdown();
    }

    private void ToggleFenceVisibility(object? parameter)
    {
        if (parameter is Fence fence)
        {
            fence.IsVisible = !fence.IsVisible;
            SaveData();
        }
    }

    private void AddFence(object? parameter)
    {
        var fence = new Fence
        {
            Name = $"新分区{Fences.Count + 1}",
            Left = 50,
            Top = 50,
            Width = 300,
            Height = 250,
            IsVisible = true
        };

        Fences.Add(fence);
        SaveData();
    }

    private void DeleteFence(object? parameter)
    {
        if (parameter is Fence fence)
        {
            Fences.Remove(fence);
            SaveData();
        }
    }

    private void AddRule(object? parameter)
    {
        if (parameter is Fence fence)
        {
            var rule = new FenceRule
            {
                Keyword = "新规则",
                IsEnabled = true
            };

            fence.Rules.Add(rule);
            SaveData();
        }
    }

    private void DeleteRule(object? parameter)
    {
        if (parameter is Tuple<Fence, FenceRule> tuple)
        {
            tuple.Item1.Rules.Remove(tuple.Item2);
            SaveData();
        }
    }

    private void OpenFile(object? parameter)
    {
        if (parameter is string filePath && System.IO.File.Exists(filePath))
        {
            try
            {
                var fence = Fences.FirstOrDefault(f => f.FilePaths.Contains(filePath));
                if (fence != null)
                {
                    _fenceService.AddRecentFile(fence, filePath);
                    SaveData();
                }

                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                {
                    FileName = filePath,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show($"无法打开文件: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void OpenRecentFile(object? parameter)
    {
        OpenFile(parameter);
    }

    public FenceService GetFenceService() => _fenceService;

    private void EnsureRecentFenceExists()
    {
        var recentFence = Fences.FirstOrDefault(f => f.FileTypeCategory == "最近使用");
        if (recentFence != null)
        {
            UpdateRecentFenceFiles(recentFence);
            return;
        }

        var (screenW, screenH) = FenceService.GetPrimaryWorkArea();
        double maxHeight = Math.Min(screenH * 0.6, 500);
        double defaultHeight = Math.Max(maxHeight, 350);
        double defaultWidth = Math.Min(280, (screenW * 0.45) / (Fences.Count + 1) - 10);
        double gap = 12;

        var recent = new Fence
        {
            Name = "最近使用",
            FileTypeCategory = "最近使用",
            Left = 50,
            Top = 50,
            Width = defaultWidth,
            Height = defaultHeight,
            IsVisible = _appData.ShowRecentFence
        };

        UpdateRecentFenceFiles(recent);
        Fences.Insert(0, recent);
        
        for (int i = 1; i < Fences.Count; i++)
        {
            Fences[i].Left = 50 + i * (defaultWidth + gap);
        }
        
        LogService.Info("已创建'最近使用'分区，放置在最左边");
    }

    public void UpdateRecentFenceFiles()
    {
        var recentFence = Fences.FirstOrDefault(f => f.FileTypeCategory == "最近使用");
        if (recentFence != null)
        {
            UpdateRecentFenceFiles(recentFence);
        }
    }

    private void UpdateRecentFenceFiles(Fence recentFence)
    {
        recentFence.FilePaths.Clear();
        foreach (var item in _appData.RecentFiles)
        {
            if (System.IO.File.Exists(item.FilePath) || System.IO.Directory.Exists(item.FilePath))
            {
                recentFence.FilePaths.Add(item.FilePath);
            }
        }
    }

    public void SaveData()
    {
        _appData.Todos = Todos;
        _appData.Fences = Fences;
        _appData.AutoStartEnabled = AutoStartEnabled;
        _storageService.Save(_appData);
    }

    public void SaveFencePosition(Fence fence)
    {
        SaveData();
    }

    public void AddFileToFence(Fence fence, string filePath)
    {
        if (!fence.FilePaths.Contains(filePath))
        {
            fence.FilePaths.Add(filePath);
            _fenceService.AddRecentFile(fence, filePath);
            SaveData();
        }
    }

    private void ResetConfig(object? parameter)
    {
        try
        {
            var configPath = _storageService.GetAppDataPath();
            var dataFile = System.IO.Path.Combine(configPath, "appdata.json");
            if (System.IO.File.Exists(dataFile))
            {
                System.IO.File.Delete(dataFile);
                LogService.Info($"配置文件已删除: {dataFile}");
            }
        }
        catch (Exception ex)
        {
            LogService.Error("清除配置文件失败", ex);
        }
    }

    private void RescanDesktop(object? parameter)
    {
        try
        {
            // 清空所有分区的文件列表，重新扫描
            foreach (var fence in Fences)
            {
                fence.FilePaths.Clear();
                fence.RecentFiles.Clear();
            }

            _fenceService.AutoOrganizeDesktopFiles(Fences);

            // 刷新窗口
            if (System.Windows.Application.Current is App app)
            {
                app.RefreshFenceWindows();
            }

            SaveData();
            LogService.Info("用户手动重新扫描完成");
        }
        catch (Exception ex)
        {
            LogService.Error("重新扫描桌面文件失败", ex);
        }
    }

    private void ArchiveDesktopFiles(object? parameter)
    {
        try
        {
            var result = MessageBox.Show(
                "确定要将已收纳的桌面文件移动到归档文件夹吗？\n\n归档位置：文档/DesktopAssistant/Archive\n\n此操作不会删除任何文件，只是将文件移动到归档文件夹，收纳区中的路径会自动更新。",
                "归档桌面文件",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            int movedCount = _fenceService.ArchiveDesktopFiles(Fences);

            if (System.Windows.Application.Current is App app)
            {
                app.RefreshFenceWindows();
            }

            SaveData();

            MessageBox.Show(
                $"归档完成！\n\n共移动 {movedCount} 个文件到归档文件夹。\n\n归档位置：文档/DesktopAssistant/Archive",
                "归档完成",
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            LogService.Info($"用户执行归档操作，移动了 {movedCount} 个文件");
        }
        catch (Exception ex)
        {
            LogService.Error("归档桌面文件失败", ex);
            MessageBox.Show($"归档失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}

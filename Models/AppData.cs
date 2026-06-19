using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DesktopAssistant.Models;

public enum ThemeMode
{
    Light,
    Dark,
    Auto
}

public enum FileDisplayMode
{
    List,
    Icon
}

public class AppData : INotifyPropertyChanged
{
    private ObservableCollection<TodoItem> _todos = new();
    private ObservableCollection<Fence> _fences = new();
    private bool _autoStartEnabled;
    private double _todoWidgetLeft = 100;
    private double _todoWidgetTop = 100;
    private bool _isFirstRun = true;
    private bool _desktopOrganized;
    private ThemeMode _theme = ThemeMode.Light;
    private double _fenceOpacity = 1.0;
    private double _todoWidgetOpacity = 1.0;
    private FileDisplayMode _fileDisplayMode = FileDisplayMode.List;
    private bool _showRecentFence = true;
    private ObservableCollection<RecentFileItem> _recentFiles = new();
    private int _autoDarkStartHour = 18;
    private int _autoDarkEndHour = 7;
    private bool _isTopmost = true;
    private bool _hideDesktopIcons;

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

    public bool AutoStartEnabled
    {
        get => _autoStartEnabled;
        set => SetField(ref _autoStartEnabled, value);
    }

    public double TodoWidgetLeft
    {
        get => _todoWidgetLeft;
        set => SetField(ref _todoWidgetLeft, value);
    }

    public double TodoWidgetTop
    {
        get => _todoWidgetTop;
        set => SetField(ref _todoWidgetTop, value);
    }

    public bool IsFirstRun
    {
        get => _isFirstRun;
        set => SetField(ref _isFirstRun, value);
    }

    public bool DesktopOrganized
    {
        get => _desktopOrganized;
        set => SetField(ref _desktopOrganized, value);
    }

    public ThemeMode Theme
    {
        get => _theme;
        set => SetField(ref _theme, value);
    }

    public double FenceOpacity
    {
        get => _fenceOpacity;
        set => SetField(ref _fenceOpacity, value);
    }

    public double TodoWidgetOpacity
    {
        get => _todoWidgetOpacity;
        set => SetField(ref _todoWidgetOpacity, value);
    }

    public FileDisplayMode FileDisplayMode
    {
        get => _fileDisplayMode;
        set => SetField(ref _fileDisplayMode, value);
    }

    public bool ShowRecentFence
    {
        get => _showRecentFence;
        set => SetField(ref _showRecentFence, value);
    }

    public ObservableCollection<RecentFileItem> RecentFiles
    {
        get => _recentFiles;
        set => SetField(ref _recentFiles, value);
    }

    public int AutoDarkStartHour
    {
        get => _autoDarkStartHour;
        set => SetField(ref _autoDarkStartHour, value);
    }

    public int AutoDarkEndHour
    {
        get => _autoDarkEndHour;
        set => SetField(ref _autoDarkEndHour, value);
    }

    public bool IsTopmost
    {
        get => _isTopmost;
        set => SetField(ref _isTopmost, value);
    }

    public bool HideDesktopIcons
    {
        get => _hideDesktopIcons;
        set => SetField(ref _hideDesktopIcons, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

public class RecentFileItem : INotifyPropertyChanged
{
    private string _filePath = string.Empty;
    private DateTime _lastUsed;
    private int _useCount;

    public string FilePath
    {
        get => _filePath;
        set => SetField(ref _filePath, value);
    }

    public DateTime LastUsed
    {
        get => _lastUsed;
        set => SetField(ref _lastUsed, value);
    }

    public int UseCount
    {
        get => _useCount;
        set => SetField(ref _useCount, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected virtual void OnPropertyChanged([CallerMemberName] string? propertyName = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}

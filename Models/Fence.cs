using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DesktopAssistant.Models;

public class Fence : INotifyPropertyChanged
{
    private string _id = Guid.NewGuid().ToString();
    private string _name = string.Empty;
    private double _left;
    private double _top;
    private double _width = 300;
    private double _height = 250;
    private bool _isVisible = true;
    private ObservableCollection<FenceRule> _rules = new();
    private ObservableCollection<string> _filePaths = new();
    private ObservableCollection<string> _recentFiles = new();
    private string _fileTypeCategory = string.Empty;
    private bool _isExpanded = true;
    private string _targetDirectory = string.Empty;

    public string Id
    {
        get => _id;
        set => SetField(ref _id, value);
    }

    public string Name
    {
        get => _name;
        set => SetField(ref _name, value);
    }

    public double Left
    {
        get => _left;
        set => SetField(ref _left, value);
    }

    public double Top
    {
        get => _top;
        set => SetField(ref _top, value);
    }

    public double Width
    {
        get => _width;
        set => SetField(ref _width, value);
    }

    public double Height
    {
        get => _height;
        set => SetField(ref _height, value);
    }

    public bool IsVisible
    {
        get => _isVisible;
        set => SetField(ref _isVisible, value);
    }

    public ObservableCollection<FenceRule> Rules
    {
        get => _rules;
        set => SetField(ref _rules, value);
    }

    public ObservableCollection<string> FilePaths
    {
        get => _filePaths;
        set => SetField(ref _filePaths, value);
    }

    public ObservableCollection<string> RecentFiles
    {
        get => _recentFiles;
        set => SetField(ref _recentFiles, value);
    }

    public string FileTypeCategory
    {
        get => _fileTypeCategory;
        set => SetField(ref _fileTypeCategory, value);
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetField(ref _isExpanded, value);
    }

    public string TargetDirectory
    {
        get => _targetDirectory;
        set => SetField(ref _targetDirectory, value);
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

using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace DesktopAssistant.Models;

public class FenceRule : INotifyPropertyChanged
{
    private string _id = Guid.NewGuid().ToString();
    private string _keyword = string.Empty;
    private bool _isEnabled = true;

    public string Id
    {
        get => _id;
        set => SetField(ref _id, value);
    }

    public string Keyword
    {
        get => _keyword;
        set => SetField(ref _keyword, value);
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetField(ref _isEnabled, value);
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

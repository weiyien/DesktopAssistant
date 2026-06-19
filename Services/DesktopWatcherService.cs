using System.Collections.Concurrent;
using System.IO;

namespace DesktopAssistant.Services;

public sealed class DesktopWatcherService : IDisposable
{
    public static DesktopWatcherService Instance { get; } = new();

    public event Action<string>? FileCreated;
    public event Action<string>? FileDeleted;
    public event Action<string, string>? FileRenamed;
    public event Action<string>? FileChanged;

    private readonly string _desktopPath;
    private FileSystemWatcher? _watcher;
    private bool _isRunning;
    private bool _disposed;

    // 防抖机制：记录路径+事件类型 的最后触发时间
    private readonly ConcurrentDictionary<string, DateTime> _lastTriggered = new();
    private const int DebounceMs = 500;

    private DesktopWatcherService()
    {
        _desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
    }

    public void Start()
    {
        if (_isRunning || _disposed) return;
        if (string.IsNullOrEmpty(_desktopPath) || !Directory.Exists(_desktopPath))
        {
            LogService.Warn($"桌面目录不存在或无法获取: {_desktopPath}");
            return;
        }

        try
        {
            _watcher = new FileSystemWatcher(_desktopPath)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.DirectoryName,
                EnableRaisingEvents = true
            };

            _watcher.Created += OnCreated;
            _watcher.Deleted += OnDeleted;
            _watcher.Renamed += OnRenamed;
            _watcher.Changed += OnChanged;
            _watcher.Error += OnError;

            _isRunning = true;
            LogService.Info($"桌面目录监控已启动: {_desktopPath}");
        }
        catch (Exception ex)
        {
            LogService.Error("启动桌面目录监控失败", ex);
            _watcher?.Dispose();
            _watcher = null;
        }
    }

    public void Stop()
    {
        if (!_isRunning) return;

        try
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Created -= OnCreated;
                _watcher.Deleted -= OnDeleted;
                _watcher.Renamed -= OnRenamed;
                _watcher.Changed -= OnChanged;
                _watcher.Error -= OnError;
                _watcher.Dispose();
                _watcher = null;
            }

            _isRunning = false;
            _lastTriggered.Clear();
            LogService.Info("桌面目录监控已停止");
        }
        catch (Exception ex)
        {
            LogService.Error("停止桌面目录监控异常", ex);
        }
    }

    private void OnCreated(object sender, FileSystemEventArgs e)
    {
        if (!ShouldTrigger("created_" + e.FullPath)) return;
        LogService.Info($"桌面文件创建: {e.FullPath}");
        FileCreated?.Invoke(e.FullPath);
    }

    private void OnDeleted(object sender, FileSystemEventArgs e)
    {
        if (!ShouldTrigger("deleted_" + e.FullPath)) return;
        LogService.Info($"桌面文件删除: {e.FullPath}");
        FileDeleted?.Invoke(e.FullPath);
    }

    private void OnRenamed(object sender, RenamedEventArgs e)
    {
        string key = $"renamed_{e.OldFullPath}|{e.FullPath}";
        if (!ShouldTrigger(key)) return;
        LogService.Info($"桌面文件重命名: {e.OldFullPath} -> {e.FullPath}");
        FileRenamed?.Invoke(e.OldFullPath, e.FullPath);
    }

    private void OnChanged(object sender, FileSystemEventArgs e)
    {
        if (!ShouldTrigger("changed_" + e.FullPath)) return;
        LogService.Info($"桌面文件变化: {e.FullPath}");
        FileChanged?.Invoke(e.FullPath);
    }

    private void OnError(object sender, ErrorEventArgs e)
    {
        LogService.Error("FileSystemWatcher 错误", e.GetException());
    }

    // 防抖检查：500ms 内同一路径+同一事件类型只触发一次
    private bool ShouldTrigger(string key)
    {
        DateTime now = DateTime.Now;
        if (_lastTriggered.TryGetValue(key, out DateTime last) && (now - last).TotalMilliseconds < DebounceMs)
        {
            return false;
        }
        _lastTriggered[key] = now;

        // 清理过旧条目，避免字典无限增长
        if (_lastTriggered.Count > 100)
        {
            var expired = _lastTriggered.Where(kvp => (now - kvp.Value).TotalMilliseconds > DebounceMs).Select(kvp => kvp.Key).ToList();
            foreach (string k in expired)
            {
                _lastTriggered.TryRemove(k, out _);
            }
        }

        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;

        Stop();
        _disposed = true;
        GC.SuppressFinalize(this);
    }

    ~DesktopWatcherService()
    {
        Dispose();
    }
}

using System;
using System.IO;
using System.Text;
using System.Threading;

namespace DesktopAssistant.Services;

public static class LogService
{
    private static readonly object _lock = new();
    private static string _logDir = string.Empty;
    private static string _logFilePath = string.Empty;
    private static bool _initialized;
    private static StringBuilder _buffer = new();
    private static bool _bufferOnly;

    public static string LogDir
    {
        get
        {
            if (string.IsNullOrEmpty(_logDir)) EnsureInitialized();
            return _logDir;
        }
    }

    public static string LogFilePath
    {
        get
        {
            if (string.IsNullOrEmpty(_logFilePath)) EnsureInitialized();
            return _logFilePath;
        }
    }

    private static void EnsureInitialized()
    {
        if (_initialized) return;

        try
        {
            // Prefer exe directory, fallback to %APPDATA%
            var exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
            var baseDir = !string.IsNullOrEmpty(exePath)
                ? Path.GetDirectoryName(exePath)
                : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

            if (string.IsNullOrEmpty(baseDir))
                baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DesktopAssistant");

            _logDir = Path.Combine(baseDir, "logs");

            if (!Directory.Exists(_logDir))
                Directory.CreateDirectory(_logDir);

            _logFilePath = Path.Combine(_logDir, $"DesktopAssistant_{DateTime.Now:yyyyMMdd}.log");
            _initialized = true;

            WriteLine("========================================");
            WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 日志系统初始化");
            WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] 日志文件: {_logFilePath}");
            WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] OS: {Environment.OSVersion}");
            WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] Runtime: {Environment.Version}");
            WriteLine("========================================");
        }
        catch (Exception ex)
        {
            // Fallback - buffer in memory only
            _bufferOnly = true;
            _initialized = true;
            _buffer.AppendLine($"[CRITICAL] LogService init failed: {ex.Message}");
        }
    }

    public static void Info(string message)
    {
        EnsureInitialized();
        WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [INFO] {message}");
    }

    public static void Warn(string message)
    {
        EnsureInitialized();
        WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [WARN] {message}");
    }

    public static void Error(string message, Exception? exception = null)
    {
        EnsureInitialized();
        var sb = new StringBuilder();
        sb.Append($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] [ERROR] {message}");
        if (exception != null)
        {
            sb.AppendLine();
            sb.Append($"    Type: {exception.GetType().Name}");
            sb.AppendLine();
            sb.Append($"    Message: {exception.Message}");
            if (!string.IsNullOrEmpty(exception.StackTrace))
            {
                sb.AppendLine();
                sb.Append($"    StackTrace: {exception.StackTrace}");
            }
            if (exception.InnerException != null)
            {
                sb.AppendLine();
                sb.Append($"    InnerException: {exception.InnerException.GetType().Name}: {exception.InnerException.Message}");
            }
        }
        WriteLine(sb.ToString());
    }

    public static void Fatal(string message, Exception? exception = null)
    {
        EnsureInitialized();
        Error($"[FATAL] {message}", exception);
        Flush();
    }

    private static void WriteLine(string line)
    {
        lock (_lock)
        {
            _buffer.AppendLine(line);

            if (!_bufferOnly && !string.IsNullOrEmpty(_logFilePath))
            {
                try
                {
                    File.AppendAllText(_logFilePath, line + Environment.NewLine);
                    _buffer.Clear();
                }
                catch
                {
                    // If file write fails, keep in buffer
                }
            }
        }
    }

    public static void Flush()
    {
        if (_bufferOnly || _buffer.Length == 0) return;

        lock (_lock)
        {
            try
            {
                File.AppendAllText(_logFilePath, _buffer.ToString());
                _buffer.Clear();
            }
            catch
            {
                // swallow - can't write, can only keep in memory
            }
        }
    }

    public static string GetBufferedLog()
    {
        return _buffer.ToString();
    }
}

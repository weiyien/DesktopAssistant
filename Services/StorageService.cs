using DesktopAssistant.Models;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DesktopAssistant.Services;

public class StorageService
{
    private readonly string _appDataPath;
    private readonly string _dataFilePath;

    public StorageService()
    {
        _appDataPath = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "data");
        _dataFilePath = Path.Combine(_appDataPath, "appdata.json");

        if (!Directory.Exists(_appDataPath))
        {
            Directory.CreateDirectory(_appDataPath);
        }
    }

    public AppData Load()
    {
        try
        {
            if (File.Exists(_dataFilePath))
            {
                LogService.Info($"加载数据文件: {_dataFilePath}");
                var json = File.ReadAllText(_dataFilePath);
                var data = JsonSerializer.Deserialize<AppData>(json, new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true,
                    Converters = { new JsonStringEnumConverter() }
                });
                if (data != null)
                {
                    LogService.Info($"数据加载成功: Fences={data.Fences.Count}, Todos={data.Todos.Count}, IsFirstRun={data.IsFirstRun}");
                    return data;
                }
                LogService.Warn("JSON 反序列化结果为空，返回默认数据");
            }
            else
            {
                LogService.Info($"数据文件不存在，使用默认数据: {_dataFilePath}");
            }
        }
        catch (Exception ex)
        {
            LogService.Error($"加载数据失败: {_dataFilePath}", ex);
        }

        return new AppData();
    }

    public void Save(AppData data)
    {
        try
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Converters = { new JsonStringEnumConverter() }
            };
            var json = JsonSerializer.Serialize(data, options);
            
            if (File.Exists(_dataFilePath))
            {
                try
                {
                    File.Delete(_dataFilePath);
                }
                catch
                {
                    var tempPath = _dataFilePath + ".tmp";
                    File.WriteAllText(tempPath, json);
                    File.Replace(tempPath, _dataFilePath, null);
                    return;
                }
            }
            
            File.WriteAllText(_dataFilePath, json);
            LogService.Info($"数据保存成功: {_dataFilePath}");
        }
        catch (Exception ex)
        {
            LogService.Error($"保存数据失败: {_dataFilePath}", ex);
        }
    }

    public string ExportToJson(AppData data)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };
        return JsonSerializer.Serialize(data, options);
    }

    public AppData? ImportFromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<AppData>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            });
        }
        catch
        {
            return null;
        }
    }

    public void ExportToFile(AppData data, string filePath)
    {
        var json = ExportToJson(data);
        File.WriteAllText(filePath, json);
    }

    public AppData? ImportFromFile(string filePath)
    {
        try
        {
            var json = File.ReadAllText(filePath);
            return ImportFromJson(json);
        }
        catch
        {
            return null;
        }
    }

    public string GetAppDataPath() => _appDataPath;
}

using DesktopAssistant.Models;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;

namespace DesktopAssistant.Services;

public class FenceService
{
    private static readonly string[] FolderExtensions = { ".folder" };

    private static readonly string[] DocumentExtensions = new[]
    {
        ".doc",".docx",".pdf",".txt",".rtf",".odt",
        ".xls",".xlsx",".ppt",".pptx",".md",
        ".csv",".wps"
    };

    private static readonly string[] AppExtensions = new[]
    {
        ".exe",".msi",".app",".dmg",".apk",".bat",".cmd",".ps1",".lnk",".url"
    };

    public static readonly string[] DefaultFenceNames = { "文件夹", "文档", "应用程序" };

    public static (double Width, double Height) GetPrimaryWorkArea()
    {
        try
        {
            var bounds = SystemParameters.WorkArea;
            return (bounds.Width, bounds.Height);
        }
        catch
        {
            return (1920, 1000);
        }
    }

    public void InitializeDefaultFences(ObservableCollection<Fence> fences, double startLeft = 50, double startTop = 50)
    {
        if (fences.Count > 0) return;

        var (screenW, screenH) = GetPrimaryWorkArea();
        double maxHeight = Math.Min(screenH * 0.6, 500);
        double defaultHeight = Math.Max(maxHeight, 350);
        double defaultWidth = Math.Min(280, (screenW * 0.45) / DefaultFenceNames.Length - 10);
        double gap = 12;

        for (int i = 0; i < DefaultFenceNames.Length; i++)
        {
            var name = DefaultFenceNames[i];
            double left = startLeft + i * (defaultWidth + gap);

            fences.Add(new Fence
            {
                Name = name,
                FileTypeCategory = name,
                Left = left,
                Top = startTop,
                Width = defaultWidth,
                Height = defaultHeight,
                IsVisible = true
            });
        }
    }

    public void AutoOrganizeDesktopFiles(ObservableCollection<Fence> fences)
    {
        try
        {
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (!Directory.Exists(desktopPath))
            {
                LogService.Warn($"桌面路径不存在: {desktopPath}");
                return;
            }

            var files = Directory.GetFiles(desktopPath);
            var dirs = Directory.GetDirectories(desktopPath);
            LogService.Info($"扫描桌面: {desktopPath}，文件 {files.Length} 个，文件夹 {dirs.Length} 个");

            foreach (var file in files)
            {
                LogService.Info($"发现文件: {file}");
            }

            int added = 0;

            foreach (var file in files)
            {
                if (!File.Exists(file)) continue;
                var fence = FindMatchingFence(file, fences);
                if (fence == null)
                {
                    LogService.Info($"文件 {file} 没有匹配的分区");
                    continue;
                }
                if (!fence.FilePaths.Contains(file))
                {
                    fence.FilePaths.Add(file);
                    AddRecentFile(fence, file);
                    added++;
                    LogService.Info($"文件 {file} 已添加到 {fence.Name}");
                }
            }

            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                var fence = FindMatchingFence(dir, fences);
                if (fence == null) continue;
                if (!fence.FilePaths.Contains(dir))
                {
                    fence.FilePaths.Add(dir);
                    AddRecentFile(fence, dir);
                    added++;
                }
            }

            LogService.Info($"桌面文件整理完成: 扫描 {files.Length + dirs.Length} 项，收纳 {added} 项");
        }
        catch (Exception ex)
        {
            LogService.Error("桌面文件自动整理失败", ex);
        }
    }

    public string GetFileCategory(string filePath)
    {
        try
        {
            // 优先判断是否为目录（桌面文件夹）
            if (Directory.Exists(filePath))
                return "文件夹";

            var ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (DocumentExtensions.Contains(ext)) return "文档";
            if (AppExtensions.Contains(ext)) return "应用程序";
            return string.Empty;
        }
        catch { return string.Empty; }
    }

    public Fence? FindMatchingFence(string filePath, IEnumerable<Fence> fences)
    {
        var fileName = Path.GetFileName(filePath);

        // 1) 关键词规则优先
        foreach (var fence in fences)
        {
            foreach (var rule in fence.Rules.Where(r => r.IsEnabled))
            {
                if (fileName.Contains(rule.Keyword, StringComparison.OrdinalIgnoreCase))
                    return fence;
            }
        }

        // 2) 文件类型匹配
        var category = GetFileCategory(filePath);
        foreach (var fence in fences)
        {
            if (!string.IsNullOrEmpty(fence.FileTypeCategory) &&
                fence.FileTypeCategory.Equals(category, StringComparison.OrdinalIgnoreCase))
                return fence;
        }

        return null;
    }

    public void AddRecentFile(Fence fence, string filePath)
    {
        Application.Current?.Dispatcher.Invoke(() =>
        {
            if (fence.RecentFiles.Contains(filePath))
                fence.RecentFiles.Remove(filePath);
            fence.RecentFiles.Insert(0, filePath);
            while (fence.RecentFiles.Count > 10)
                fence.RecentFiles.RemoveAt(fence.RecentFiles.Count - 1);
        });
    }

    public IEnumerable<string> FilterFiles(string query, IEnumerable<string> files)
    {
        if (string.IsNullOrWhiteSpace(query))
            return files.Take(10);
        return files.Where(f =>
            Path.GetFileName(f).Contains(query, StringComparison.OrdinalIgnoreCase))
            .Take(10);
    }

    public int ArchiveDesktopFiles(ObservableCollection<Fence> fences)
    {
        try
        {
            // 直接在应用程序目录下创建归档文件夹
            var appBaseDir = AppDomain.CurrentDomain.BaseDirectory;
            var archiveBasePath = Path.Combine(appBaseDir, "ArchivedFiles");

            if (!Directory.Exists(archiveBasePath))
            {
                Directory.CreateDirectory(archiveBasePath);
                LogService.Info($"创建归档根目录: {archiveBasePath}");
            }

            LogService.Info($"归档根目录: {archiveBasePath}");
            LogService.Info($"待归档分区数量: {fences.Count}");

            int movedCount = 0;

            foreach (var fence in fences)
            {
                // 每个收纳区对应一个子文件夹
                var fenceArchivePath = Path.Combine(archiveBasePath, SanitizeFolderName(fence.Name));
                
                if (!Directory.Exists(fenceArchivePath))
                {
                    Directory.CreateDirectory(fenceArchivePath);
                    LogService.Info($"创建收纳区归档文件夹: {fenceArchivePath}");
                }

                var filesToMove = new List<string>(fence.FilePaths);
                LogService.Info($"分区 {fence.Name} 待归档文件数量: {filesToMove.Count}");
                
                foreach (var filePath in filesToMove)
                {
                    try
                    {
                        // 检查文件/文件夹是否存在
                        if (!File.Exists(filePath) && !Directory.Exists(filePath))
                        {
                            LogService.Warn($"文件不存在，跳过: {filePath}");
                            continue;
                        }

                        var fileName = Path.GetFileName(filePath);
                        var newPath = Path.Combine(fenceArchivePath, fileName);

                        // 处理重名文件
                        if (File.Exists(newPath) || Directory.Exists(newPath))
                        {
                            var ext = Path.GetExtension(fileName);
                            var nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
                            int counter = 1;
                            while (File.Exists(newPath) || Directory.Exists(newPath))
                            {
                                newPath = Path.Combine(fenceArchivePath, $"{nameWithoutExt}_{counter}{ext}");
                                counter++;
                            }
                        }

                        // 移动文件或文件夹
                        if (Directory.Exists(filePath))
                        {
                            Directory.Move(filePath, newPath);
                        }
                        else
                        {
                            File.Move(filePath, newPath);
                        }

                        // 更新收纳区中的文件路径
                        int index = fence.FilePaths.IndexOf(filePath);
                        if (index >= 0)
                        {
                            fence.FilePaths[index] = newPath;
                        }

                        movedCount++;
                        LogService.Info($"移动文件: {filePath} -> {newPath}");
                    }
                    catch (Exception ex)
                    {
                        LogService.Error($"移动文件失败: {filePath}", ex);
                    }
                }
            }

            LogService.Info($"归档完成: 共移动 {movedCount} 个文件");
            return movedCount;
        }
        catch (Exception ex)
        {
            LogService.Error("归档文件失败", ex);
            return 0;
        }
    }

    private string SanitizeFolderName(string name)
    {
        // 替换文件名中不合法的字符
        var invalidChars = Path.GetInvalidFileNameChars();
        var sanitized = name;
        foreach (var c in invalidChars)
        {
            sanitized = sanitized.Replace(c, '_');
        }
        return sanitized;
    }
}

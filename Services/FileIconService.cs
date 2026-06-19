using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopAssistant.Services;

/// <summary>
/// 文件图标提取服务 - 从文件/快捷方式提取系统关联图标
/// </summary>
public static class FileIconService
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x000000100;
    private const uint SHGFI_SMALLICON = 0x000000001;
    private const uint SHGFI_LARGEICON = 0x000000000;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x000000010;
    private const uint SHGFI_ADDOVERLAYS = 0x000000020;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x00000080;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x00000010;

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, out SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyIcon(IntPtr hIcon);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource> _iconCache =
        new System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource>();

    /// <summary>
    /// 从文件路径获取关联图标。对于 .lnk 快捷方式，会优先提取其目标程序的原始图标。
    /// </summary>
    /// <param name="filePath">文件路径，可以是 .lnk 快捷方式或普通文件</param>
    /// <param name="large">true=32x32，false=16x16</param>
    /// <returns>ImageSource 用于 WPF 显示</returns>
    public static ImageSource? GetIcon(string filePath, bool large = false)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return null;

        var cacheKey = $"{(large ? "L" : "S")}|{filePath}";
        if (_iconCache.TryGetValue(cacheKey, out var cached))
        {
            return cached;
        }

        ImageSource? icon = null;

        try
        {
            // 1) 如果是 .lnk 快捷方式，先解析目标路径，从目标程序提取图标
            if (filePath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
            {
                var targetPath = ResolveShortcutTarget(filePath);
                if (!string.IsNullOrWhiteSpace(targetPath))
                {
                    icon = ExtractIconFromPath(targetPath, large);
                    if (icon == null && File.Exists(targetPath))
                    {
                        icon = ExtractIconUsingSystemDrawing(targetPath);
                    }
                }
            }

            // 2) 如果上面失败（或不是快捷方式），直接从文件路径提取
            if (icon == null)
            {
                icon = ExtractIconFromPath(filePath, large);
            }

            // 3) 再尝试使用 System.Drawing 作为备选（支持文件和文件夹）
            if (icon == null && (File.Exists(filePath) || Directory.Exists(filePath)))
            {
                icon = ExtractIconUsingSystemDrawing(filePath);
            }

            // 4) 对于不存在的路径（如目标已删除的快捷方式），尝试通过文件扩展名获取系统默认图标
            if (icon == null)
            {
                icon = ExtractIconByExtension(filePath, large);
            }

            // 5) 最后尝试获取通用文件夹图标
            if (icon == null && Directory.Exists(filePath))
            {
                icon = GetDefaultFolderIcon(large);
            }

            if (icon != null)
            {
                try { icon.Freeze(); } catch { }
                _iconCache.TryAdd(cacheKey, icon);
            }
        }
        catch
        {
            // 静默失败
        }

        return icon;
    }

    private static ImageSource? ExtractIconFromPath(string filePath, bool large)
    {
        try
        {
            uint flags = SHGFI_ICON | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON) | SHGFI_ADDOVERLAYS;

            bool isDirectory = Directory.Exists(filePath);

            uint fileAttributes = 0;
            if (isDirectory)
            {
                flags |= SHGFI_USEFILEATTRIBUTES;
                fileAttributes = FILE_ATTRIBUTE_DIRECTORY;
            }

            var shfi = new SHFILEINFO();
            var result = SHGetFileInfo(filePath, fileAttributes, out shfi, (uint)Marshal.SizeOf(shfi), flags);

            if (result == IntPtr.Zero) return null;
            if (shfi.hIcon == IntPtr.Zero) return null;

            try
            {
                var image = Imaging.CreateBitmapSourceFromHIcon(
                    shfi.hIcon,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());

                return image;
            }
            finally
            {
                DestroyIcon(shfi.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? ExtractIconUsingSystemDrawing(string filePath)
    {
        try
        {
            using var icon = Icon.ExtractAssociatedIcon(filePath);
            if (icon == null) return null;

            using var bitmap = icon.ToBitmap();
            var hBitmap = bitmap.GetHicon();

            try
            {
                var image = Imaging.CreateBitmapSourceFromHIcon(
                    hBitmap,
                    Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());

                return image;
            }
            finally
            {
                DestroyIcon(hBitmap);
            }
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? ExtractIconByExtension(string filePath, bool large)
    {
        try
        {
            // 构造一个假文件路径（在临时目录下）以便 SHGetFileInfo 能根据扩展名返回默认图标
            var ext = System.IO.Path.GetExtension(filePath);
            if (string.IsNullOrWhiteSpace(ext)) return null;

            var tempFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "__icon_probe__" + ext);
            try
            {
                if (!File.Exists(tempFile))
                {
                    using (File.Create(tempFile)) { }
                }
            }
            catch { return null; }

            try
            {
                uint flags = SHGFI_ICON | SHGFI_USEFILEATTRIBUTES | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON);
                var shfi = new SHFILEINFO();
                var result = SHGetFileInfo(tempFile, FILE_ATTRIBUTE_NORMAL, out shfi, (uint)Marshal.SizeOf(shfi), flags);

                if (result == IntPtr.Zero || shfi.hIcon == IntPtr.Zero) return null;

                try
                {
                    var image = Imaging.CreateBitmapSourceFromHIcon(
                        shfi.hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    return image;
                }
                finally
                {
                    DestroyIcon(shfi.hIcon);
                }
            }
            catch
            {
                return null;
            }
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// 解析 .lnk 快捷方式的目标路径。同时支持 URL 快捷方式和特殊文件夹。
    /// </summary>
    public static string? ResolveShortcutTarget(string shortcutPath)
    {
        try
        {
            if (!File.Exists(shortcutPath)) return null;

            // 使用 COM 对象解析快捷方式（支持 .lnk）
            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return null;

            dynamic? shell = Activator.CreateInstance(shellType);
            if (shell == null) return null;

            try
            {
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                var target = shortcut.TargetPath;
                if (!string.IsNullOrWhiteSpace(target)) return target;
            }
            catch { }

            return null;
        }
        catch
        {
            return null;
        }
    }

    private static ImageSource? GetDefaultFolderIcon(bool large)
    {
        try
        {
            var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "__folder_icon_probe__");
            if (!Directory.Exists(tempDir))
            {
                Directory.CreateDirectory(tempDir);
            }

            try
            {
                uint flags = SHGFI_ICON | (large ? SHGFI_LARGEICON : SHGFI_SMALLICON) | SHGFI_ADDOVERLAYS;
                var shfi = new SHFILEINFO();
                var result = SHGetFileInfo(tempDir, FILE_ATTRIBUTE_DIRECTORY, out shfi, (uint)Marshal.SizeOf(shfi), flags);

                if (result != IntPtr.Zero && shfi.hIcon != IntPtr.Zero)
                {
                    try
                    {
                        var image = Imaging.CreateBitmapSourceFromHIcon(
                            shfi.hIcon,
                            Int32Rect.Empty,
                            BitmapSizeOptions.FromEmptyOptions());
                        return image;
                    }
                    finally
                    {
                        DestroyIcon(shfi.hIcon);
                    }
                }
            }
            finally
            {
                try { Directory.Delete(tempDir); } catch { }
            }
        }
        catch { }

        return null;
    }

    /// <summary>
    /// 清空图标缓存（当图标显示设置变更时调用）
    /// </summary>
    public static void ClearCache()
    {
        try
        {
            _iconCache.Clear();
        }
        catch { }
    }
}

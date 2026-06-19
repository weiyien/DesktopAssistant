using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopAssistant.Services;

public class FileOperationService
{
    private const int FO_DELETE = 3;
    private const int FOF_NOCONFIRMATION = 0x0010;
    private const int FOF_ALLOWUNDO = 0x0040;
    private const int FOF_SILENT = 0x0004;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public int wFunc;
        public string pFrom;
        public string pTo;
        public short fFlags;
        public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT lpFileOp);

    public bool DeleteToRecycleBin(string path)
    {
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path))
                return false;

            var sh = new SHFILEOPSTRUCT
            {
                wFunc = FO_DELETE,
                pFrom = path + '\0' + '\0',
                fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT
            };

            int result = SHFileOperation(ref sh);
            return result == 0;
        }
        catch
        {
            return false;
        }
    }

    public string NewFolder(string parentPath, string folderName = "新建文件夹")
    {
        string targetPath = Path.Combine(parentPath, folderName);
        string uniquePath = GetUniquePath(targetPath);
        Directory.CreateDirectory(uniquePath);
        return uniquePath;
    }

    public string NewTextFile(string parentPath, string fileName = "新建文本文档.txt")
    {
        string targetPath = Path.Combine(parentPath, fileName);
        string uniquePath = GetUniquePath(targetPath);
        using var fs = File.Create(uniquePath);
        return uniquePath;
    }

    private static string GetUniquePath(string targetPath)
    {
        if (!File.Exists(targetPath) && !Directory.Exists(targetPath))
            return targetPath;

        string directory = Path.GetDirectoryName(targetPath) ?? string.Empty;
        string fileNameWithoutExt = Path.GetFileNameWithoutExtension(targetPath);
        string extension = Path.GetExtension(targetPath);
        bool isDirectory = !Path.HasExtension(targetPath) || Directory.Exists(targetPath);

        int counter = 2;
        string newPath;
        while (true)
        {
            if (isDirectory)
            {
                newPath = Path.Combine(directory, $"{fileNameWithoutExt} ({counter}){extension}");
            }
            else
            {
                newPath = Path.Combine(directory, $"{fileNameWithoutExt} ({counter}){extension}");
            }

            if (!File.Exists(newPath) && !Directory.Exists(newPath))
                return newPath;

            counter++;
        }
    }

    public bool OpenFile(string path)
    {
        try
        {
            if (!File.Exists(path))
                return false;

            using var process = new Process();
            process.StartInfo = new ProcessStartInfo(path)
            {
                UseShellExecute = true
            };
            process.Start();
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool OpenContainingFolder(string filePath)
    {
        try
        {
            if (!File.Exists(filePath))
                return false;

            using var process = new Process();
            process.StartInfo = new ProcessStartInfo("explorer.exe")
            {
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true
            };
            process.Start();
            return true;
        }
        catch
        {
            return false;
        }
    }
}

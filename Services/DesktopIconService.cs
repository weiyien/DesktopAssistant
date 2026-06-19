using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Text;

namespace DesktopAssistant.Services;

public static class DesktopIconService
{
    [DllImport("user32.dll")]
    private static extern IntPtr FindWindow(string? lpClassName, string? lpWindowName);

    [DllImport("user32.dll")]
    private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string? lpszClass, string? lpszWindow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const int SW_SHOWNORMAL = 1;

    public static void SetDesktopIconsVisible(bool visible)
    {
        try
        {
            LogService.Info($"尝试设置桌面图标可见性: {visible}");

            // 方法1: 直接找到桌面图标的 ListView 控件并显示/隐藏
            bool result = ToggleDesktopListView(visible);
            LogService.Info($"方法1(ToggleDesktopListView)结果: {result}");

            // 方法2: 修改注册表中的 HideIcons 值（持久化设置）
            bool regResult = SetRegistryHideIcons(!visible);
            LogService.Info($"方法2(注册表HideIcons)结果: {regResult}");

            LogService.Info(visible ? "桌面图标设置为显示" : "桌面图标设置为隐藏");
        }
        catch (Exception ex)
        {
            LogService.Error("设置桌面图标显示状态失败", ex);
        }
    }

    private static IntPtr GetDesktopListView()
    {
        // 桌面窗口层级: Progman -> SHELLDLL_DefView -> SysListView32
        // Windows 10/11 可能有多个 WorkerW 窗口
        IntPtr progman = FindWindow("Progman", null);
        IntPtr defView = IntPtr.Zero;
        IntPtr listView = IntPtr.Zero;

        // 先尝试 Progman
        if (progman != IntPtr.Zero)
        {
            defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (defView != IntPtr.Zero)
            {
                listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
                if (listView != IntPtr.Zero)
                {
                    LogService.Info("找到 Progman -> SHELLDLL_DefView -> SysListView32");
                    return listView;
                }
            }
        }

        // 如果没找到，尝试 WorkerW (Windows 10/11)
        LogService.Info("尝试查找 WorkerW 窗口...");
        IntPtr workerW = IntPtr.Zero;
        EnumWindows((hWnd, lParam) =>
        {
            var sb = new StringBuilder(256);
            GetClassName(hWnd, sb, sb.Capacity);
            if (sb.ToString() == "WorkerW")
            {
                IntPtr tempDefView = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (tempDefView != IntPtr.Zero)
                {
                    workerW = hWnd;
                    defView = tempDefView;
                    return false; // 停止枚举
                }
            }
            return true;
        }, IntPtr.Zero);

        if (workerW != IntPtr.Zero && defView != IntPtr.Zero)
        {
            listView = FindWindowEx(defView, IntPtr.Zero, "SysListView32", null);
            if (listView != IntPtr.Zero)
            {
                LogService.Info("找到 WorkerW -> SHELLDLL_DefView -> SysListView32");
                return listView;
            }
        }

        LogService.Warn("未找到桌面图标 ListView 窗口");
        return IntPtr.Zero;
    }

    private static bool ToggleDesktopListView(bool visible)
    {
        try
        {
            IntPtr listView = GetDesktopListView();
            if (listView == IntPtr.Zero)
            {
                LogService.Warn("无法获取桌面图标 ListView，尝试备用方案");
                return ToggleProgmanWindow(visible);
            }

            bool result = ShowWindow(listView, visible ? SW_SHOW : SW_HIDE);
            LogService.Info($"已对 ListView 窗口调用 ShowWindow, visible={visible}, 结果={result}");
            return result;
        }
        catch (Exception ex)
        {
            LogService.Error($"ToggleDesktopListView 异常: {ex.Message}");
            return false;
        }
    }

    private static bool ToggleProgmanWindow(bool visible)
    {
        try
        {
            // 备用方案: 直接隐藏/显示 Progman 或 WorkerW
            IntPtr progman = FindWindow("Progman", null);
            if (progman != IntPtr.Zero)
            {
                bool result = ShowWindow(progman, visible ? SW_SHOWNORMAL : SW_HIDE);
                LogService.Info($"已对 Progman 窗口调用 ShowWindow, visible={visible}, 结果={result}");
                return result;
            }

            // 尝试 WorkerW
            IntPtr workerW = IntPtr.Zero;
            EnumWindows((hWnd, lParam) =>
            {
                var sb = new StringBuilder(256);
                GetClassName(hWnd, sb, sb.Capacity);
                if (sb.ToString() == "WorkerW")
                {
                    IntPtr defView = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                    if (defView != IntPtr.Zero)
                    {
                        workerW = hWnd;
                        return false;
                    }
                }
                return true;
            }, IntPtr.Zero);

            if (workerW != IntPtr.Zero)
            {
                bool result = ShowWindow(workerW, visible ? SW_SHOWNORMAL : SW_HIDE);
                LogService.Info($"已对 WorkerW 窗口调用 ShowWindow, visible={visible}, 结果={result}");
                return result;
            }

            return false;
        }
        catch (Exception ex)
        {
            LogService.Error($"ToggleProgmanWindow 异常: {ex.Message}");
            return false;
        }
    }

    private static bool SetRegistryHideIcons(bool hide)
    {
        try
        {
            // 正确的注册表位置: HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced
            // 值名可能是 HideIcons (DWORD)
            string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, true);
            if (key == null)
            {
                LogService.Warn("无法打开 Advanced 注册表项");
                return false;
            }

            int value = hide ? 1 : 0;
            key.SetValue("HideIcons", value, RegistryValueKind.DWord);
            LogService.Info($"已设置注册表 HideIcons = {value}");
            return true;
        }
        catch (Exception ex)
        {
            LogService.Error($"SetRegistryHideIcons 异常: {ex.Message}");
            return false;
        }
    }

    public static bool IsDesktopIconsVisible()
    {
        try
        {
            // 检查 ListView 窗口是否可见
            IntPtr listView = GetDesktopListView();
            if (listView != IntPtr.Zero)
            {
                bool visible = IsWindowVisible(listView);
                LogService.Info($"桌面图标 ListView 可见性: {visible}");
                return visible;
            }

            // 备用: 检查注册表
            string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, false);
            if (key != null)
            {
                var value = key.GetValue("HideIcons");
                if (value != null)
                {
                    bool hidden = (int)value == 1;
                    return !hidden;
                }
            }

            return true;
        }
        catch (Exception ex)
        {
            LogService.Warn($"IsDesktopIconsVisible 异常: {ex.Message}");
            return true;
        }
    }
}

using DesktopAssistant.Helpers;
using DesktopAssistant.Models;
using DesktopAssistant.Services;
using DesktopAssistant.ViewModels;
using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Threading.Tasks;
using System.Windows.Interop;
using System.Runtime.InteropServices;

namespace DesktopAssistant.Views;

public partial class FenceWindow : Window
{
    private readonly Fence _fence;
    private readonly MainViewModel _viewModel;
    private readonly FenceService _fenceService;
    private List<string> _allFiles = new();
    private bool _iconMode;
    private bool _searchActive;
    private bool _isCollapsed;
    private double _originalHeight;

    public FenceWindow(Fence fence, MainViewModel viewModel)
    {
        try
        {
            LogService.Info($"FenceWindow 初始化: Name={fence.Name}, Left={fence.Left}, Top={fence.Top}, Size={fence.Width}x{fence.Height}, IsExpanded={fence.IsExpanded}");
            InitializeComponent();
            _fence = fence;
            _viewModel = viewModel;
            _fenceService = viewModel.GetFenceService();
            DataContext = _fence;
            MagnetSnap.RegisterWindow(this);
            Width = fence.Width;
            _originalHeight = fence.Height;
            
            if (fence.IsExpanded)
            {
                Height = fence.Height;
                _isCollapsed = false;
                CollapseIcon.Text = "▲";
            }
            else
            {
                Height = 44;
                _isCollapsed = true;
                CollapseIcon.Text = "▼";
                SearchBar.Visibility = Visibility.Collapsed;
            }
            
            LogService.Info($"FenceWindow '{fence.Name}' 初始化成功，包含 {fence.FilePaths.Count} 个文件，状态={(_isCollapsed ? "收起" : "展开")}");
        }
        catch (Exception ex)
        {
            LogService.Fatal($"FenceWindow '{fence.Name}' 构造失败", ex);
            throw;
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ApplyOpacity();
            RefreshFileDisplay();
        }
        catch (Exception ex) { LogService.Error($"FenceWindow '{_fence.Name}' Window_Loaded 异常", ex); }
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        try
        {
            MagnetSnap.UnregisterWindow(this);
            _viewModel.SaveFencePosition(_fence);
        }
        catch (Exception ex) { LogService.Error($"FenceWindow '{_fence.Name}' Window_Closing 异常", ex); }
    }

    private void ApplyMagnetAndSave()
    {
        try
        {
            var (newLeft, newTop) = MagnetSnap.SnapTo(this, Left, Top);
            
            (newLeft, newTop) = ResolveOverlap(newLeft, newTop);
            
            if (Math.Abs(newLeft - Left) > 0.01 || Math.Abs(newTop - Top) > 0.01)
            {
                Left = newLeft;
                Top = newTop;
            }
            _fence.Left = Left;
            _fence.Top = Top;
            _fence.Width = Width;
            _fence.Height = Height;
            _viewModel.SaveData();
        }
        catch (Exception ex) { LogService.Warn($"磁吸处理失败: {ex.Message}"); }
    }

    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    private (double Left, double Top) ResolveOverlap(double currentLeft, double currentTop)
    {
        double newLeft = currentLeft;
        double newTop = currentTop;
        double w = Width;
        double h = Height;

        foreach (var other in MagnetSnap.GetOtherWindows(this))
        {
            if (other == this || !other.IsVisible) continue;
            
            double oLeft = other.Left;
            double oTop = other.Top;
            double oWidth = other.Width;
            double oRight = oLeft + oWidth;
            double thisRight = newLeft + w;

            bool horizontalOverlap = newLeft < oRight && thisRight > oLeft;
            
            if (horizontalOverlap)
            {
                GetCursorPos(out POINT cursorPos);
                double mouseX = cursorPos.X;
                
                double distanceToLeft = mouseX - oLeft;
                double distanceToRight = oRight - mouseX;
                
                if (distanceToLeft < distanceToRight)
                {
                    newLeft = oLeft - w - 8;
                }
                else
                {
                    newLeft = oRight + 8;
                }
                
                newTop = oTop;
                
                newLeft = Math.Max(System.Windows.SystemParameters.WorkArea.Left, newLeft);
                newLeft = Math.Min(System.Windows.SystemParameters.WorkArea.Right - w, newLeft);
                newTop = Math.Max(System.Windows.SystemParameters.WorkArea.Top, newTop);
                newTop = Math.Min(System.Windows.SystemParameters.WorkArea.Bottom - h, newTop);
            }
        }

        return (newLeft, newTop);
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            NameTextBox.Focus();
            NameTextBox.SelectAll();
            e.Handled = true;
        }
        else if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
                ApplyMagnetAndSave();
                e.Handled = true;
            }
            catch (InvalidOperationException ex) { LogService.Warn($"TitleBar DragMove 失败: {ex.Message}"); }
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.Handled) return;
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
        {
            try
            {
                DragMove();
                ApplyMagnetAndSave();
                e.Handled = true;
            }
            catch (InvalidOperationException ex) { LogService.Warn($"Window DragMove 失败: {ex.Message}"); }
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _fence.IsVisible = false;
        _viewModel.SaveData();
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!_isCollapsed)
        {
            _fence.Width = Width;
            _fence.Height = Height;
            _originalHeight = Height;
            _viewModel.SaveData();
        }
    }

    private void CollapseButton_Click(object sender, RoutedEventArgs e)
    {
        _fence.IsExpanded = !_fence.IsExpanded;
        
        if (_fence.IsExpanded)
        {
            ExpandWindow();
            CollapseIcon.Text = "▲";
        }
        else
        {
            CollapseWindow();
            CollapseIcon.Text = "▼";
        }
        
        _viewModel.SaveData();
    }

    private void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        if (_isCollapsed)
        {
            ExpandWindow();
        }
    }

    private void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isCollapsed && !_fence.IsExpanded)
        {
            CollapseWindow();
        }
    }

    private void ExpandWindow()
    {
        _isCollapsed = false;
        Height = _originalHeight;
        CollapseIcon.Text = "▲";
        if (_searchActive) SearchBar.Visibility = Visibility.Visible;
        _viewModel.SaveData();
    }

    private void CollapseWindow()
    {
        _isCollapsed = true;
        Height = 44;
        CollapseIcon.Text = "▼";
        SearchBar.Visibility = Visibility.Collapsed;
        _viewModel.SaveData();
    }

    private void ViewModeButton_Click(object sender, RoutedEventArgs e)
    {
        _iconMode = !_iconMode;
        ViewModeIcon.Text = _iconMode ? "☰" : "▦";
        RefreshFileDisplay();
    }

    private void SearchButton_Click(object sender, RoutedEventArgs e)
    {
        _searchActive = !_searchActive;
        SearchBar.Visibility = _searchActive ? Visibility.Visible : Visibility.Collapsed;
        if (_searchActive)
        {
            SearchTextBox.Focus();
        }
        else
        {
            SearchTextBox.Text = "搜索...";
        }
    }

    private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (SearchTextBox.Text == "搜索...") return;
        bool hasText = !string.IsNullOrWhiteSpace(SearchTextBox.Text);
        ClearSearchIcon.Visibility = hasText ? Visibility.Visible : Visibility.Collapsed;
        RefreshFileDisplay();
    }

    private void SearchTextBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (SearchTextBox.Text == "搜索...") SearchTextBox.Text = "";
    }

    private void SearchTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(SearchTextBox.Text))
        {
            SearchTextBox.Text = "搜索...";
            ClearSearchIcon.Visibility = Visibility.Collapsed;
        }
    }

    private void ClearSearchIcon_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        SearchTextBox.Text = "";
        ClearSearchIcon.Visibility = Visibility.Collapsed;
        SearchTextBox.Focus();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            foreach (var file in files) ProcessFile(file);
        }
    }

    private void FileListBox_Drop(object sender, DragEventArgs e)
    {
        Window_Drop(sender, e);
    }

    private void FileListBox_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        string? filePath = null;
        if (_iconMode)
        {
            if (e.Source is FrameworkElement fe && fe.Tag is string fp1) filePath = fp1;
            if (filePath == null && e.OriginalSource is FrameworkElement fe2 && fe2.Tag is string fp2) filePath = fp2;
        }
        else
        {
            if (FileListBox.SelectedItem is FrameworkElement fe && fe.Tag is string fp) filePath = fp;
        }

        if (filePath != null) OpenFile(filePath);
    }

    private void IconItem_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.Source is FrameworkElement fe && fe.Tag is string filePath)
        {
            OpenFile(filePath);
        }
    }

    private void RefreshFileDisplay()
    {
        _allFiles = _fence.FilePaths.ToList();

        List<string> displayFiles;
        if (_searchActive && !string.IsNullOrWhiteSpace(SearchTextBox.Text) && SearchTextBox.Text != "搜索...")
        {
            var keyword = SearchTextBox.Text.Trim().ToLower();
            displayFiles = _allFiles.Where(f =>
            {
                try { return System.IO.Path.GetFileName(f).ToLower().Contains(keyword); }
                catch { return false; }
            }).ToList();
        }
        else
        {
            displayFiles = _allFiles;
        }

        if (_iconMode)
        {
            FileListBox.Visibility = Visibility.Collapsed;
            IconScrollViewer.Visibility = Visibility.Visible;
            IconPanel.Children.Clear();
            foreach (var file in displayFiles) AddIconItem(file);
        }
        else
        {
            FileListBox.Visibility = Visibility.Visible;
            IconScrollViewer.Visibility = Visibility.Collapsed;
            FileListBox.Items.Clear();
            foreach (var file in displayFiles) FileListBox.Items.Add(CreateListItem(file));
        }

        FileCountText.Text = $"{displayFiles.Count} 个文件";
        EmptyState.Visibility = displayFiles.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Text = _searchActive ? "没有找到匹配的文件" : "拖拽文件到这里";
    }

    private const bool UseRealIcons = true;

    private const bool UseEmojiIcons = false;

    private FrameworkElement CreateListItem(string filePath)
    {
        var container = new Grid
        {
            Tag = filePath,
            Margin = new Thickness(0)
        };
        var col0 = new ColumnDefinition { Width = GridLength.Auto };
        var col1 = new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) };
        container.ColumnDefinitions.Add(col0);
        container.ColumnDefinitions.Add(col1);

        var iconBorder = new Border
        {
            Width = 28,
            Height = 28,
            Margin = new Thickness(4, 3, 8, 3),
            CornerRadius = new CornerRadius(3),
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var iconImage = new Image
        {
            Width = 24,
            Height = 24,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
        RenderOptions.SetBitmapScalingMode(iconImage, BitmapScalingMode.HighQuality);
        iconBorder.Background = Brushes.Transparent;
        iconBorder.Child = iconImage;
        LoadRealIcon(iconImage, filePath, large: false);

        var nameText = new TextBlock
        {
            Text = GetFileName(filePath),
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Foreground = TryFindResource("TextBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(31, 31, 31)),
            ToolTip = filePath
        };

        Grid.SetColumn(iconBorder, 0);
        Grid.SetColumn(nameText, 1);
        container.Children.Add(iconBorder);
        container.Children.Add(nameText);

        container.MouseRightButtonDown += (s, e) => ShowFileContextMenu(e, filePath);

        return container;
    }

    private void AddIconItem(string filePath)
    {
        var border = new Border
        {
            Width = 72,
            Height = 80,
            Margin = new Thickness(4),
            CornerRadius = new CornerRadius(4),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            Tag = filePath
        };

        var stack = new StackPanel
        {
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var iconImage = new Image
        {
            Width = 36,
            Height = 36,
            Stretch = Stretch.Uniform,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 6, 0, 4)
        };
        RenderOptions.SetBitmapScalingMode(iconImage, BitmapScalingMode.HighQuality);
        stack.Children.Add(iconImage);
        LoadRealIcon(iconImage, filePath, large: true);

        var name = new TextBlock
        {
            Text = GetFileName(filePath),
            FontSize = 10,
            Foreground = TryFindResource("TextBrush") as Brush ?? new SolidColorBrush(Color.FromRgb(31, 31, 31)),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(2, 0, 2, 4),
            MaxWidth = 64
        };

        stack.Children.Add(name);
        border.Child = stack;
        border.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ClickCount == 2) OpenFile(filePath);
        };
        border.MouseRightButtonDown += (s, e) => ShowFileContextMenu(e, filePath);
        IconPanel.Children.Add(border);
    }

    private static void LoadRealIcon(Image image, string filePath, bool large = false)
    {
        Task.Run(() =>
        {
            try
            {
                var icon = FileIconService.GetIcon(filePath, large);
                if (icon != null)
                {
                    image.Dispatcher.Invoke(() =>
                    {
                        image.Source = icon;
                    });
                }
            }
            catch
            {
            }
        });
    }

    private static string GetFileIcon(string filePath, bool useEmoji)
    {
        if (!useEmoji)
        {
            try
            {
                if (Directory.Exists(filePath)) return "📁";
                var ext = System.IO.Path.GetExtension(filePath).ToUpperInvariant();
                if (string.IsNullOrEmpty(ext)) return "📄";
                return ext.Length > 4 ? ext.Substring(0, 4) : ext;
            }
            catch { return "📄"; }
        }

        try
        {
            if (Directory.Exists(filePath)) return "📁";
            var ext = System.IO.Path.GetExtension(filePath).ToLowerInvariant();
            return ext switch
            {
                ".exe" or ".msi" or ".bat" or ".cmd" or ".lnk" => "⚙️",
                ".doc" or ".docx" => "📝",
                ".pdf" => "📕",
                ".xls" or ".xlsx" or ".csv" => "📊",
                ".ppt" or ".pptx" => "📋",
                ".txt" or ".md" => "📃",
                ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".ico" or ".webp" => "🖼️",
                ".mp4" or ".avi" or ".mkv" or ".mov" or ".wmv" or ".flv" => "🎬",
                ".mp3" or ".wav" or ".flac" or ".m4a" or ".ogg" => "🎵",
                ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => "📦",
                ".url" => "🔗",
                _ => "📄"
            };
        }
        catch { return "📄"; }
    }

    private static string GetFileName(string filePath)
    {
        try { return System.IO.Path.GetFileName(filePath); }
        catch { return filePath; }
    }

    private void RemoveFile_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            string? filePath = null;
            if (sender is Button btn && btn.DataContext is string fp) filePath = fp;
            if (filePath == null) return;

            _fence.FilePaths.Remove(filePath);
            RefreshFileDisplay();
            _viewModel.SaveData();
        }
        catch (Exception ex) { LogService.Error($"RemoveFile_Click 异常", ex); }
    }

    private void ProcessFile(string filePath)
    {
        if (!File.Exists(filePath) && !Directory.Exists(filePath)) return;

        var targetFence = _fenceService.FindMatchingFence(filePath, _viewModel.Fences);
        if (targetFence == null) return;

        if (!targetFence.FilePaths.Contains(filePath))
            _viewModel.AddFileToFence(targetFence, filePath);

        if (targetFence.Id == _fence.Id)
            RefreshFileDisplay();
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr ILCreateFromPath([MarshalAs(UnmanagedType.LPWStr)] string pszPath);

    [DllImport("shell32.dll")]
    private static extern void ILFree(IntPtr pidl);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int TrackPopupMenu(IntPtr hMenu, uint uFlags, int x, int y, int nReserved, IntPtr hWnd, IntPtr prcRect);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyMenu(IntPtr hMenu);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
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

    [ComImport]
    [Guid("000214e6-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellFolder
    {
        [PreserveSig]
        int ParseDisplayName(IntPtr hwnd, IntPtr pbc, [MarshalAs(UnmanagedType.LPWStr)] string pszDisplayName, ref uint pchEaten, out IntPtr ppidl, ref uint pdwAttributes);
        [PreserveSig]
        int EnumObjects(IntPtr hwnd, uint grfFlags, out IntPtr ppenumIDList);
        [PreserveSig]
        int BindToObject(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig]
        int BindToStorage(IntPtr pidl, IntPtr pbc, ref Guid riid, out IntPtr ppv);
        [PreserveSig]
        int CompareIDs(IntPtr lParam, IntPtr pidl1, IntPtr pidl2);
        [PreserveSig]
        int CreateViewObject(IntPtr hwndOwner, ref Guid riid, out IntPtr ppv);
        [PreserveSig]
        int GetAttributesOf(uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref uint rgfInOut);
        [PreserveSig]
        int GetUIObjectOf(IntPtr hwnd, uint cidl, [MarshalAs(UnmanagedType.LPArray)] IntPtr[] apidl, ref Guid riid, IntPtr rgfReserved, out IntPtr ppv);
        [PreserveSig]
        int GetDisplayNameOf(IntPtr pidl, uint uFlags, IntPtr pName);
        [PreserveSig]
        int SetNameOf(IntPtr hwnd, IntPtr pidl, [MarshalAs(UnmanagedType.LPWStr)] string pszName, uint uFlags, out IntPtr ppidlOut);
    }

    [ComImport]
    [Guid("000214e4-0000-0000-c000-000000000046")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IContextMenu
    {
        [PreserveSig]
        int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig]
        void InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig]
        void GetCommandString(uint idCmd, uint uFlags, IntPtr reserved, [MarshalAs(UnmanagedType.LPArray)] byte[] pszName, uint cchMax);
    }

    [ComImport]
    [Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IContextMenu2
    {
        [PreserveSig]
        int QueryContextMenu(IntPtr hMenu, uint indexMenu, uint idCmdFirst, uint idCmdLast, uint uFlags);
        [PreserveSig]
        void InvokeCommand(ref CMINVOKECOMMANDINFOEX pici);
        [PreserveSig]
        void GetCommandString(uint idCmd, uint uFlags, IntPtr reserved, [MarshalAs(UnmanagedType.LPArray)] byte[] pszName, uint cchMax);
        [PreserveSig]
        void HandleMenuMsg(uint uMsg, IntPtr wParam, IntPtr lParam);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct CMINVOKECOMMANDINFOEX
    {
        public int cbSize;
        public uint fMask;
        public IntPtr hwnd;
        public IntPtr lpVerb;
        public IntPtr lpParameters;
        public IntPtr lpDirectory;
        public int nShow;
        public int dwHotKey;
        public IntPtr hIcon;
        public IntPtr lpTitle;
        public IntPtr lpVerbW;
        public IntPtr lpParametersW;
        public IntPtr lpDirectoryW;
        public IntPtr lpTitleW;
        public int ptInvokeX;
        public int ptInvokeY;
    }

    private const uint CMF_NORMAL = 0x00000000;
    private const uint CMF_EXTENDEDVERBS = 0x00000100;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint SHGFI_PIDL = 0x00000008;

    private static Guid IID_IShellFolder = new Guid("000214e6-0000-0000-c000-000000000046");
    private static Guid IID_IContextMenu = new Guid("000214e4-0000-0000-c000-000000000046");
    private static Guid IID_IContextMenu2 = new Guid("bcfce0a0-ec17-11d0-8d10-00a0c90f2719");
    private static Guid BHID_SFObject = new Guid("3981e228-f559-11d3-8e3a-00c04f6837d5");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHBindToParent(IntPtr pidl, ref Guid riid, out IntPtr ppv, out IntPtr ppidlLast);

    private void ShowFileContextMenu(MouseButtonEventArgs e, string filePath)
    {
        e.Handled = true;

        if (!File.Exists(filePath) && !Directory.Exists(filePath)) return;

        IntPtr pidl = IntPtr.Zero;
        IntPtr parentFolder = IntPtr.Zero;
        IntPtr childPidl = IntPtr.Zero;
        IntPtr contextMenuPtr = IntPtr.Zero;
        IntPtr hMenu = IntPtr.Zero;

        try
        {
            // 创建 PIDL
            pidl = ILCreateFromPath(filePath);
            if (pidl == IntPtr.Zero) return;

            // 绑定到父文件夹
            int hr = SHBindToParent(pidl, ref IID_IShellFolder, out parentFolder, out childPidl);
            if (hr != 0 || parentFolder == IntPtr.Zero) return;

            var shellFolder = (IShellFolder)Marshal.GetObjectForIUnknown(parentFolder);
            IntPtr[] pidls = new IntPtr[] { childPidl };

            // 获取 IContextMenu
            IntPtr ctxPtr;
            hr = shellFolder.GetUIObjectOf(IntPtr.Zero, 1, pidls, ref IID_IContextMenu, IntPtr.Zero, out ctxPtr);
            if (hr != 0 || ctxPtr == IntPtr.Zero) return;

            var contextMenu = (IContextMenu)Marshal.GetObjectForIUnknown(ctxPtr);
            hMenu = CreatePopupMenu();

            uint idCmdFirst = 0x8000;
            uint idCmdLast = 0xFFFF;
            int result = contextMenu.QueryContextMenu(hMenu, 0, idCmdFirst, idCmdLast, CMF_NORMAL | CMF_EXTENDEDVERBS);

            if (result <= 0) return;

            // 获取光标位置显示菜单
            Point cursorPos = Mouse.GetPosition(this);
            Point screenPos = PointToScreen(cursorPos);

            int menuResult = TrackPopupMenu(hMenu, TPM_RETURNCMD | TPM_RIGHTBUTTON,
                (int)screenPos.X, (int)screenPos.Y, 0, new WindowInteropHelper(this).Handle, IntPtr.Zero);

            // 执行命令
            if (menuResult >= idCmdFirst)
            {
                var invokeInfo = new CMINVOKECOMMANDINFOEX();
                invokeInfo.cbSize = Marshal.SizeOf(typeof(CMINVOKECOMMANDINFOEX));
                invokeInfo.fMask = 0;
                invokeInfo.hwnd = new WindowInteropHelper(this).Handle;
                invokeInfo.lpVerb = (IntPtr)(menuResult - idCmdFirst);
                invokeInfo.nShow = 5; // SW_SHOW

                try
                {
                    contextMenu.InvokeCommand(ref invokeInfo);
                }
                catch (Exception ex)
                {
                    LogService.Error($"执行上下文菜单命令失败: {filePath}", ex);
                }
            }
        }
        catch (Exception ex)
        {
            LogService.Error($"显示系统上下文菜单失败: {filePath}", ex);
        }
        finally
        {
            if (hMenu != IntPtr.Zero) DestroyMenu(hMenu);
            if (pidl != IntPtr.Zero) ILFree(pidl);
            if (contextMenuPtr != IntPtr.Zero) Marshal.Release(contextMenuPtr);
            if (parentFolder != IntPtr.Zero) Marshal.Release(parentFolder);
        }
    }

    private void OpenFile(string filePath)
    {
        if (!File.Exists(filePath) && !Directory.Exists(filePath)) return;

        try
        {
            _fenceService.AddRecentFile(_fence, filePath);
            if (Application.Current is App app) app.AddRecentFile(filePath);
            _viewModel.SaveData();

            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            LogService.Error($"无法打开文件: {filePath}", ex);
            MessageBox.Show($"无法打开文件: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ApplyOpacity()
    {
        try
        {
            var opacity = _viewModel._appData.FenceOpacity;
            if (opacity < 0.3) opacity = 1.0;
            MainBorder.Opacity = opacity;
        }
        catch { MainBorder.Opacity = 1.0; }
    }

    public void RefreshOpacity()
    {
        try { ApplyOpacity(); }
        catch { }
    }

    private void ContentArea_MouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        var contextMenu = new ContextMenu();

        var newFolderItem = new MenuItem { Header = "新建文件夹" };
        newFolderItem.Click += (s, args) =>
        {
            try
            {
                string targetDir = _fence.TargetDirectory;
                if (string.IsNullOrEmpty(targetDir) || !Directory.Exists(targetDir))
                    targetDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

                var fileOp = new FileOperationService();
                string newPath = fileOp.NewFolder(targetDir);

                if (!_fence.FilePaths.Contains(newPath))
                    _viewModel.AddFileToFence(_fence, newPath);

                RefreshFileDisplay();
                _viewModel.SaveData();
            }
            catch (Exception ex)
            {
                LogService.Error("新建文件夹失败", ex);
            }
        };
        contextMenu.Items.Add(newFolderItem);

        var newTextFileItem = new MenuItem { Header = "新建文本文档" };
        newTextFileItem.Click += (s, args) =>
        {
            try
            {
                string targetDir = _fence.TargetDirectory;
                if (string.IsNullOrEmpty(targetDir) || !Directory.Exists(targetDir))
                    targetDir = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);

                var fileOp = new FileOperationService();
                string newPath = fileOp.NewTextFile(targetDir);

                if (!_fence.FilePaths.Contains(newPath))
                    _viewModel.AddFileToFence(_fence, newPath);

                RefreshFileDisplay();
                _viewModel.SaveData();
            }
            catch (Exception ex)
            {
                LogService.Error("新建文本文档失败", ex);
            }
        };
        contextMenu.Items.Add(newTextFileItem);

        contextMenu.IsOpen = true;
    }

    public void RefreshDisplay()
    {
        try { FileIconService.ClearCache(); RefreshFileDisplay(); ApplyOpacity(); }
        catch { }
    }

    public void RefreshTheme()
    {
        try
        {
            ApplyOpacity();
            RefreshFileDisplay();
        }
        catch { }
    }

    public void RefreshExpandState()
    {
        try
        {
            if (_fence.IsExpanded)
            {
                ExpandWindow();
            }
            else
            {
                CollapseWindow();
            }
        }
        catch { }
    }
}

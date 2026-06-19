using DesktopAssistant.Models;
using DesktopAssistant.Services;
using DesktopAssistant.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DesktopAssistant.Views;

public partial class SettingsWindow : Window
{
    private readonly MainViewModel _viewModel;
    private bool _isLoading = true;
    private Button? _activeNavButton;

    public SettingsWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;

        // 设置动态图标
        try
        {
            Icon = GenerateGearIcon();
        }
        catch
        {
            // 忽略图标生成错误
        }

        LoadSettings();
        _isLoading = false;

        // 默认选中外观
        SetActiveNav(NavAppearance);
    }

    private static ImageSource GenerateGearIcon()
    {
        int size = 32;
        var drawingVisual = new DrawingVisual();

        using (var context = drawingVisual.RenderOpen())
        {
            // 蓝色渐变背景
            var gradient = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(1, 1)
            };
            gradient.GradientStops.Add(new GradientStop(Color.FromRgb(74, 144, 226), 0.0));
            gradient.GradientStops.Add(new GradientStop(Color.FromRgb(100, 181, 246), 1.0));

            context.DrawRoundedRectangle(gradient, null, new Rect(0, 0, size, size), 6, 6);

            // 白色齿轮
            var brush = Brushes.White;

            // 齿轮齿
            for (int i = 0; i < 6; i++)
            {
                var rotateTransform = new RotateTransform(i * 60, size / 2.0, size / 2.0);
                context.PushTransform(rotateTransform);
                context.DrawRectangle(brush, null, new Rect(size / 2.0 - 2, 3, 4, 7));
                context.Pop();
            }

            // 中心圆
            context.DrawEllipse(brush, null, new Point(size / 2.0, size / 2.0), 7, 7);
            context.DrawEllipse(new SolidColorBrush(Color.FromRgb(74, 144, 226)), null,
                new Point(size / 2.0, size / 2.0), 3, 3);
        }

        var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(drawingVisual);
        bitmap.Freeze();
        return bitmap;
    }

    private void SetActiveNav(Button button)
    {
        // 取消之前激活的按钮
        if (_activeNavButton != null)
        {
            _activeNavButton.Style = (Style)FindResource("NavButtonBase");
        }

        _activeNavButton = button;
        if (_activeNavButton != null)
        {
            _activeNavButton.Style = (Style)FindResource("NavButtonActive");
        }
    }

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string tag)
        {
            SetActiveNav(button);

            // 隐藏所有面板
            PanelAppearance.Visibility = Visibility.Collapsed;
            PanelTransparency.Visibility = Visibility.Collapsed;
            PanelDesktop.Visibility = Visibility.Collapsed;
            PanelActions.Visibility = Visibility.Collapsed;
            PanelData.Visibility = Visibility.Collapsed;
            PanelAbout.Visibility = Visibility.Collapsed;

            // 显示选中面板
            switch (tag)
            {
                case "appearance":
                    PanelAppearance.Visibility = Visibility.Visible;
                    break;
                case "transparency":
                    PanelTransparency.Visibility = Visibility.Visible;
                    break;
                case "desktop":
                    PanelDesktop.Visibility = Visibility.Visible;
                    break;
                case "actions":
                    PanelActions.Visibility = Visibility.Visible;
                    break;
                case "data":
                    PanelData.Visibility = Visibility.Visible;
                    break;
                case "about":
                    PanelAbout.Visibility = Visibility.Visible;
                    break;
            }
        }
    }

    private void LoadSettings()
    {
        var appData = _viewModel._appData;

        // 主题设置
        switch (appData.Theme)
        {
            case ThemeMode.Light:
                LightThemeRadio.IsChecked = true;
                AutoThemePanel.Visibility = Visibility.Collapsed;
                break;
            case ThemeMode.Dark:
                DarkThemeRadio.IsChecked = true;
                AutoThemePanel.Visibility = Visibility.Collapsed;
                break;
            case ThemeMode.Auto:
                AutoThemeRadio.IsChecked = true;
                AutoThemePanel.Visibility = Visibility.Visible;
                break;
        }

        // 自动切换时间
        // StartHourCombo: 18点=0, 19点=1, 20点=2, 21点=3, 22点=4, 23点=5, 00点=6
        StartHourCombo.SelectedIndex = appData.AutoDarkStartHour == 0 ? 6 : appData.AutoDarkStartHour - 18;
        // EndHourCombo: 06点=0, 07点=1, 08点=2, 09点=3, 10点=4, 11点=5, 12点=6
        EndHourCombo.SelectedIndex = appData.AutoDarkEndHour - 6;

        // 透明度
        FenceOpacitySlider.Value = appData.FenceOpacity * 100;
        TodoOpacitySlider.Value = appData.TodoWidgetOpacity * 100;
        FenceOpacityText.Text = $"{(int)(appData.FenceOpacity * 100)}%";
        TodoOpacityText.Text = $"{(int)(appData.TodoWidgetOpacity * 100)}%";

        // 开机自启
        AutoStartCheckBox.IsChecked = _viewModel.AutoStartEnabled;

        // 隐藏桌面图标
        HideDesktopIconsCheckBox.IsChecked = _viewModel._appData.HideDesktopIcons;
    }

    private void ThemeRadio_Click(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;

        var app = Application.Current as App;
        if (app == null) return;

        if (LightThemeRadio.IsChecked == true)
        {
            _viewModel._appData.Theme = ThemeMode.Light;
            AutoThemePanel.Visibility = Visibility.Collapsed;
        }
        else if (DarkThemeRadio.IsChecked == true)
        {
            _viewModel._appData.Theme = ThemeMode.Dark;
            AutoThemePanel.Visibility = Visibility.Collapsed;
        }
        else if (AutoThemeRadio.IsChecked == true)
        {
            _viewModel._appData.Theme = ThemeMode.Auto;
            AutoThemePanel.Visibility = Visibility.Visible;
        }

        app.ApplyTheme(_viewModel._appData.Theme);
        _viewModel.SaveData();
    }

    private void StartHourCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        // 0->18, 1->19, 2->20, 3->21, 4->22, 5->23, 6->0
        _viewModel._appData.AutoDarkStartHour = StartHourCombo.SelectedIndex == 6 ? 0 : StartHourCombo.SelectedIndex + 18;
        _viewModel.SaveData();

        var app = Application.Current as App;
        if (app != null && _viewModel._appData.Theme == ThemeMode.Auto)
        {
            app.ApplyTheme(ThemeMode.Auto);
        }
    }

    private void EndHourCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading) return;
        // 0->6, 1->7, 2->8, 3->9, 4->10, 5->11, 6->12
        _viewModel._appData.AutoDarkEndHour = EndHourCombo.SelectedIndex + 6;
        _viewModel.SaveData();

        var app = Application.Current as App;
        if (app != null && _viewModel._appData.Theme == ThemeMode.Auto)
        {
            app.ApplyTheme(ThemeMode.Auto);
        }
    }

    private void FenceOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (FenceOpacityText == null || _isLoading) return;
        var value = (int)FenceOpacitySlider.Value;
        FenceOpacityText.Text = $"{value}%";
        _viewModel._appData.FenceOpacity = value / 100.0;
        _viewModel.SaveData();

        var app = Application.Current as App;
        app?.RefreshAllOpacities();
    }

    private void TodoOpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (TodoOpacityText == null || _isLoading) return;
        var value = (int)TodoOpacitySlider.Value;
        TodoOpacityText.Text = $"{value}%";
        _viewModel._appData.TodoWidgetOpacity = value / 100.0;
        _viewModel.SaveData();

        var app = Application.Current as App;
        app?.RefreshAllOpacities();
    }

    private void AutoStartCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;
        _viewModel.AutoStartEnabled = AutoStartCheckBox.IsChecked == true;
    }

    private void HideDesktopIconsCheckBox_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading) return;

        var hideIcons = HideDesktopIconsCheckBox.IsChecked == true;
        _viewModel._appData.HideDesktopIcons = hideIcons;
        _viewModel.SaveData();

        DesktopIconService.SetDesktopIconsVisible(!hideIcons);

        LogService.Info($"桌面图标隐藏状态已设置为: {hideIcons}");
    }

    private void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ExportDataCommand.Execute(null);
    }

    private void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ImportDataCommand.Execute(null);
    }

    private void ArchiveButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ArchiveDesktopFilesCommand.Execute(null);
    }

    private void ResetConfigButton_Click(object sender, RoutedEventArgs e)
    {
        var result = MessageBox.Show(
            "确定要清除所有配置吗？\n这将删除所有分区、待办和收纳文件记录，\n重启后恢复默认状态。",
            "清除配置",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (result == MessageBoxResult.Yes)
        {
            _viewModel.ResetConfigCommand.Execute(null);
            MessageBox.Show("配置已清除，请重启应用。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
        }
    }

    private void RescanButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.RescanDesktopCommand.Execute(null);
        MessageBox.Show("桌面文件已重新扫描并收纳。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void EmailText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try
        {
            Clipboard.SetText("1069917206@qq.com");
            ShowCopySuccess();
        }
        catch { }
    }

    private void WeChatText_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try
        {
            Clipboard.SetText("weiyien");
            ShowCopySuccess();
        }
        catch { }
    }

    private void ShowCopySuccess()
    {
        CopySuccessTip.Visibility = Visibility.Visible;

        var timer = new System.Windows.Threading.DispatcherTimer();
        timer.Interval = TimeSpan.FromSeconds(2);
        timer.Tick += (s, e) =>
        {
            CopySuccessTip.Visibility = Visibility.Collapsed;
            timer.Stop();
        };
        timer.Start();
    }

    public void RefreshTheme()
    {
        // 主题已通过 ApplyTheme 全局处理
    }

    public void SetTopmost(bool topmost)
    {
        Topmost = topmost;
    }
}

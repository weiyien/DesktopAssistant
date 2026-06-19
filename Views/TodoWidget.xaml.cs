using DesktopAssistant.Models;
using DesktopAssistant.Services;
using DesktopAssistant.ViewModels;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace DesktopAssistant.Views;

public partial class TodoWidget : Window
{
    private readonly MainViewModel _viewModel;

    public TodoWidget(MainViewModel viewModel, double left, double top)
    {
        try
        {
            LogService.Info($"TodoWidget 初始化: Left={left}, Top={top}");
            InitializeComponent();
            _viewModel = viewModel;

            Left = left;
            Top = top;
            DataContext = _viewModel;
            TodoItemsControl.ItemsSource = _viewModel.Todos;

            UpdateStats();
            LogService.Info("TodoWidget 初始化成功");
        }
        catch (Exception ex)
        {
            LogService.Fatal("TodoWidget 构造失败", ex);
            throw;
        }
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            ApplyOpacity();
            var today = DateTime.Now;
            DateTextBlock.Text = today.ToString("yyyy年MM月dd日 ddd");
        }
        catch (Exception ex)
        {
            LogService.Error("TodoWidget Window_Loaded 异常", ex);
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        try
        {
            _viewModel.SaveData();
        }
        catch (Exception ex)
        {
            LogService.Error("TodoWidget Window_Closing 异常", ex);
        }
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        try
        {
            if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
            {
                DragMove();
                e.Handled = true;
            }
        }
        catch (InvalidOperationException ex)
        {
            LogService.Warn($"TodoWidget DragMove 失败: {ex.Message}");
        }
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
    }

    private void NewTodoTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AddTodo();
        }
    }

    private void AddTodoButton_Click(object sender, RoutedEventArgs e)
    {
        AddTodo();
    }

    private void AddTodo()
    {
        var text = NewTodoTextBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;

        var todo = new TodoItem
        {
            Title = text,
            CreatedAt = DateTime.Now
        };

        _viewModel.Todos.Add(todo);
        NewTodoTextBox.Text = string.Empty;
        _viewModel.SaveData();
        UpdateStats();
    }

    private void TodoCheck_Click(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is TodoItem todo)
        {
            todo.IsCompleted = !todo.IsCompleted;
            _viewModel.SaveData();
            UpdateStats();
        }
    }

    private void DeleteTodoButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.DataContext is TodoItem todo)
        {
            _viewModel.Todos.Remove(todo);
            _viewModel.SaveData();
            UpdateStats();
        }
    }

    private void UpdateStats()
    {
        var completed = _viewModel.Todos.Count(t => t.IsCompleted);
        var remaining = _viewModel.Todos.Count(t => !t.IsCompleted);

        CompletedCountText.Text = completed.ToString();
        RemainingCountText.Text = remaining.ToString();
    }

    private void ApplyOpacity()
    {
        try
        {
            var opacity = _viewModel._appData.TodoWidgetOpacity;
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

    public void RefreshTheme()
    {
        try { ApplyOpacity(); }
        catch { }
    }

    public void SetTopmost(bool topmost)
    {
        Topmost = topmost;
    }
}

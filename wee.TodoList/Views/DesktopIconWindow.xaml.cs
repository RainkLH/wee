using System.Windows;
using System.Windows.Input;

namespace wee.TodoList.Views;

public partial class DesktopIconWindow : Window
{
    private bool _isDragging;
    private Point _dragStartPoint;

    public DesktopIconWindow()
    {
        InitializeComponent();
    }

    public void BringToVisiblePosition()
    {
        var workArea = SystemParameters.WorkArea;
        // 检查当前位置是否在屏幕可见区域内
        bool isVisible = Left >= workArea.Left - 20 &&
                         Top >= workArea.Top - 20 &&
                         Left <= workArea.Right - 20 &&
                         Top <= workArea.Bottom - 20;

        if (!isVisible)
        {
            // 移到桌面右上角
            Left = workArea.Right - 140;
            Top = workArea.Top + 20;
        }

        // 确保窗口可见并置顶
        if (!IsVisible)
            Show();
        Activate();
        Topmost = true;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            ViewModels.IconViewModel? vm = DataContext as ViewModels.IconViewModel;
            vm?.OpenDetailCommand.Execute(null);
            e.Handled = true;
            return;
        }
        _dragStartPoint = e.GetPosition(this);
        _isDragging = false;
    }

    private void Window_MouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(this);
        if (Math.Abs(pos.X - _dragStartPoint.X) > 3 || Math.Abs(pos.Y - _dragStartPoint.Y) > 3)
        {
            _isDragging = true;
            DragMove();
        }
    }

    private void Window_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isDragging) return;

        var workArea = SystemParameters.WorkArea;
        var w = ActualWidth;
        var h = ActualHeight;

        if (Left < workArea.Left)
            Left = workArea.Left;
        else if (Left + w > workArea.Right)
            Left = workArea.Right - w;

        if (Top < workArea.Top)
            Top = workArea.Top;
        else if (Top + h > workArea.Bottom)
            Top = workArea.Bottom - h;

        Services.IconPositionService.Save(Left, Top);
    }
}

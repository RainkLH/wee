using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using wee.Launcher.Services;

namespace wee.Launcher.Views;

public partial class HighlighterWindow : Window
{
    private readonly IntPtr _targetHandle;
    private double _dpiScaleX = 1.0;
    private double _dpiScaleY = 1.0;

    public HighlighterWindow(IntPtr targetHandle)
    {
        InitializeComponent();
        _targetHandle = targetHandle;

        SourceInitialized += (s, e) =>
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            int extendedStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
            // WS_EX_NOACTIVATE 是关键：只靠 XAML 的 IsHitTestVisible="False" 只能挡鼠标，
            // 键盘焦点/前台仍会落到这个透明边框上，于是 Ctrl+Shift+V 记录的"目标窗口"变成边框自己，
            // 模拟粘贴的 Ctrl+V 就打进空气里（表现为"粘贴不进我的应用"）。
            NativeMethods.SetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE,
                extendedStyle | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED | NativeMethods.WS_EX_NOACTIVATE);
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            _dpiScaleX = source.CompositionTarget.TransformToDevice.M11;
            _dpiScaleY = source.CompositionTarget.TransformToDevice.M22;
        }

        CompositionTarget.Rendering += CompositionTarget_Rendering;
    }

    private void CompositionTarget_Rendering(object? sender, EventArgs e)
    {
        // Target window has been destroyed — defer close to avoid destroying window during render pass
        if (!NativeMethods.IsWindow(_targetHandle))
        {
            Dispatcher.BeginInvoke(() => this.Close());
            return;
        }

        if (!NativeMethods.GetWindowRect(_targetHandle, out var rect))
        {
            Dispatcher.BeginInvoke(() => this.Close());
            return;
        }

        this.Left = rect.Left / _dpiScaleX;
        this.Top = rect.Top / _dpiScaleY;
        this.Width = Math.Max(0, (rect.Right - rect.Left) / _dpiScaleX);
        this.Height = Math.Max(0, (rect.Bottom - rect.Top) / _dpiScaleY);

        // 只在状态真需要变化时赋值，避免每帧都走一遍依赖属性更新
        var desired = (this.Width > 0 && this.Height > 0) ? Visibility.Visible : Visibility.Hidden;
        if (this.Visibility != desired)
            this.Visibility = desired;
    }

    protected override void OnClosed(EventArgs e)
    {
        CompositionTarget.Rendering -= CompositionTarget_Rendering;
        base.OnClosed(e);
    }
}
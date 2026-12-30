using System.Windows;
using System.Windows.Threading;
using wee.Ocr.Infrastructure;

namespace wee.Ocr;

public partial class App : Application
{
    private SingleInstance? _single;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        _single = new SingleInstance();
        if (!_single.TryAcquire())
        {
            // 第二实例：已通知首实例重读剪贴板，自己退出（不建窗口，避免闪一下）
            Shutdown();
            return;
        }

        _single.StartServer(() => Dispatcher.Invoke(() =>
            (MainWindow as MainWindow)?.HandleSecondInstance()));

        // 主窗口显式创建（App.xaml 不设 StartupUri）
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 逐项保护：关闭路径上任何一次抛出都会让进程以未处理异常终止
        try { _single?.Dispose(); } catch { }
        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        // 应用级异常呈现到状态栏并标记已处理，避免整个进程崩掉，不弹模态对话框
        if (MainWindow is MainWindow main)
            main.ShowFatalError(e.Exception.Message);
        e.Handled = true;
    }
}
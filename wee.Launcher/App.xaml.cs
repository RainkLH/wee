using System.IO.Pipes;
using System.Windows;
using System.Windows.Threading;
using wee.Launcher.Services;

namespace wee.Launcher;

public partial class App : System.Windows.Application
{
    private const string _appInfo = "欢迎使用wee:1、提供保持唤醒工具；2、提供程序快速启动工具";

    /// <summary>
    /// 单实例锁。以前 Launcher 没有这一层：开机自启 + 手动双击就会起两份（实测日志里 13 秒内
    /// 三次"启动"，其中一份的 Alt+Space / Ctrl+Shift+V 全部注册失败）。后果不只是热键被抢——
    /// 持有热键的那一份可能是**另一个版本**的 exe，于是"改了代码但现象没变"；两份还都在
    /// 往同一个 clipboard_history.json 写，互相覆盖。
    /// </summary>
    private const string MutexName = @"Global\wee.Launcher.Singleton";
    private const string PipeName = "wee.Launcher.IPC";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private MainWindow? _mainWindow;

    private DateTime _lastErrorToast = DateTime.MinValue;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 兜底：全项目原本没有任何全局异常处理，任何未捕获异常都会直接终结进程——
        // 表现就是"托盘图标消失、所有热键失效、剪切板不再记录"，而现场只剩事件日志里
        // 一条 0xe0434352。记下来源并让程序继续跑，同时留一行可查的日志。
        this.DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;

        SimpleLog.Info("wee.Launcher 启动");

        if (!TryAcquireSingleton())
            return;

        CheckAppList();
        StartIpcServer();

        // 主窗口改由这里显式创建（App.xaml 的 StartupUri 已移除）：
        // 否则第二个实例在 OnStartup 里 Shutdown 之前，WPF 已经把 StartupUri 的窗口建出来了，
        // 会闪一下窗口、也会去抢注热键。
        _mainWindow = new MainWindow();
        _mainWindow.Show();
    }

    /// <summary>已有实例在跑时：通知它把主窗口呈现出来，本进程退出。返回 false 表示不该继续启动。</summary>
    private bool TryAcquireSingleton()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew)
        {
            _ownsMutex = true;
            return true;
        }

        SimpleLog.Info("检测到已有 wee.Launcher 实例在运行，转由其显示主窗口，本实例退出");
        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(1000);
            using var writer = new StreamWriter(client);
            writer.Write("SHOW_MAIN");
            writer.Flush();
        }
        catch (Exception ex)
        {
            SimpleLog.Warn($"通知已有实例失败：{ex.GetType().Name}: {ex.Message}");
        }

        Current.Shutdown();
        return false;
    }

    private void StartIpcServer()
    {
        _ = Task.Run(async () =>
        {
            while (true)
            {
                try
                {
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.In);
                    await server.WaitForConnectionAsync();
                    using var reader = new StreamReader(server);
                    var msg = await reader.ReadToEndAsync();
                    if (msg == "SHOW_MAIN")
                    {
                        Dispatcher.Invoke(() => _mainWindow?.PresentFromSecondInstance());
                    }
                }
                catch { /* 单轮管道失败不影响服务，下一轮继续等 */ }
            }
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 只有真正持有互斥体的实例才能释放，否则抛 ApplicationException；托盘/清理也逐项兜住
        try
        {
            if (_ownsMutex) _mutex?.ReleaseMutex();
        }
        catch { /* 退出路径上的失败不再放大 */ }
        finally
        {
            _mutex?.Dispose();
            _mutex = null;
        }

        base.OnExit(e);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        HandleUnhandled(e.Exception);
        e.Handled = true;
    }

    private void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        HandleUnhandled(e.ExceptionObject as Exception, isTerminating: e.IsTerminating);
    }

    private void HandleUnhandled(Exception? exception, bool isTerminating = false)
    {
        SimpleLog.Error($"未捕获异常（{(isTerminating ? "进程将终止" : "已忽略并继续")}）", exception);

        // 同一位置反复抛错时不要刷屏，30 秒内只提示一次
        if (DateTime.Now - _lastErrorToast < TimeSpan.FromSeconds(30)) return;
        _lastErrorToast = DateTime.Now;

        var detail = exception == null ? "未知错误" : $"{exception.GetType().Name}: {exception.Message}";
        System.Windows.MessageBox.Show(
            $"{(isTerminating ? "wee 遇到致命错误，即将退出。\n\n" : "wee 遇到一个错误，已跳过以保持继续运行。\n\n")}{detail}"
          + $"\n\n详情见日志：{Path.Combine(SimpleLog.DataDirectory, "logs", "launcher.log")}",
            "wee", MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void CheckAppList()
    {
        if (AppRegister.Apps.Any())
            return;
        AppRegister.RegistAppinfo("?", "关于", "cmd.exe", $"/k echo {_appInfo}");
    }
}

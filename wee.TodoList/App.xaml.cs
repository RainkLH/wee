using System.Drawing;
using System.IO.Pipes;
using wee.TodoList.Services;
using wee.TodoList.Views;

namespace wee.TodoList;

public partial class App : Application
{
    private static Mutex? _mutex;
    private static bool _ownsMutex;
    private const string PipeName = "wee.TodoList.IPC";
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private DesktopIconWindow? _iconWindow;
    private TodoService? _todoService;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!TryAcquireSingleton())
            return;

        StartIpcServer();

        var dbService = new DatabaseService();
        Task.Run(() => dbService.InitializeAsync()).GetAwaiter().GetResult();

        _todoService = new TodoService(dbService);

        // 桌面悬浮图标
        _iconWindow = new DesktopIconWindow();
        var position = IconPositionService.Load();
        if (position != null)
        {
            _iconWindow.Left = position.Left;
            _iconWindow.Top = position.Top;
        }
        else
        {
            var defaultPos = IconPositionService.GetDefaultPosition();
            _iconWindow.Left = defaultPos.Left;
            _iconWindow.Top = defaultPos.Top;
        }

        var iconViewModel = new ViewModels.IconViewModel(_todoService, _iconWindow);
        _iconWindow.DataContext = iconViewModel;
        _iconWindow.Show();
        _ = iconViewModel.RefreshAsync();

        // 系统托盘图标
        CreateTrayIcon();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 逐项保护：这里任何一次抛出都会让进程以未处理异常终止（事件日志里的 0xe0434352），
        // 而 OnExit 正处在关闭路径上——表现就是退出时通知区留下僵尸图标。
        try
        {
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
        }
        catch { /* 托盘清理失败不影响退出 */ }

        // 只有真正持有互斥体的实例才能释放：第二实例的 _mutex 对象虽然存在但并未拥有锁，
        // 无条件 ReleaseMutex 会抛 "Object synchronization method was called from an
        // unsynchronized block of code"，导致二次启动变成崩溃退出。
        try
        {
            if (_ownsMutex) _mutex?.ReleaseMutex();
        }
        catch { /* 同上 */ }
        finally
        {
            _mutex?.Dispose();
            _mutex = null;
        }

        base.OnExit(e);
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "待办管理",
            Visible = true
        };

        var startupMenu = new System.Windows.Forms.ToolStripMenuItem("开机自启");
        startupMenu.DropDownItems.Add("注册", null, (_, _) => AutoStartUpService.SetStartup());
        startupMenu.DropDownItems.Add("取消", null, (_, _) => AutoStartUpService.CancelStartup());

        var menu = new System.Windows.Forms.ContextMenuStrip();
        menu.Items.Add("显示图标", null, (_, _) => LocateIconWindow());
        menu.Items.Add("查看待办", null, (_, _) => DetailWindow.ShowOrActivate(_todoService!));
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(startupMenu);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) =>
        {
            if (_iconWindow != null)
                IconPositionService.Save(_iconWindow.Left, _iconWindow.Top);
            _trayIcon!.Visible = false;
            Current.Shutdown();
        });

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) => DetailWindow.ShowOrActivate(_todoService!);
    }

    private void LocateIconWindow()
    {
        if (_iconWindow == null) return;
        _iconWindow.BringToVisiblePosition();
    }

    private static Icon LoadTrayIcon()
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "todo.ico");
        if (File.Exists(path))
            return new Icon(path);
        return SystemIcons.Application;
    }

    private static bool TryAcquireSingleton()
    {
        _mutex = new Mutex(true, @"Global\wee.TodoList.Singleton", out bool createdNew);
        if (createdNew)
        {
            _ownsMutex = true;
            return true;
        }

        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(1000);
            using var writer = new StreamWriter(client);
            writer.Write("SHOW_DETAIL");
            writer.Flush();
        }
        catch { }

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
                    if (msg == "SHOW_DETAIL")
                    {
                        Dispatcher.Invoke(() =>
                        {
                            var todoService = new TodoService(
                                new DatabaseService());
                            DetailWindow.ShowOrActivate(todoService);
                        });
                    }
                }
                catch { }
            }
        });
    }
}

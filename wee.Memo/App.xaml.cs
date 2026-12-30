using System.IO.Pipes;
using wee.Memo.Models;
using wee.Memo.Services;
using wee.Memo.Views;

namespace wee.Memo;

public partial class App : Application
{
    private const string MutexName = @"Global\wee.Memo.Singleton";
    private const string PipeName = "wee.Memo.IPC";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private DatabaseService? _dbService;
    private MemoService? _memoService;
    private System.Windows.Forms.NotifyIcon? _trayIcon;
    private readonly List<MemoWindow> _openMemoWindows = new();

    public static Action<MemoWindow>? RegisterMemoWindow { get; private set; }
    public static Action<MemoItem>? CloseMemoWindowForItem { get; private set; }

    public void RegisterWindow(MemoWindow window)
    {
        _openMemoWindows.Add(window);
        window.Closed += (_, _) => _openMemoWindows.Remove(window);
    }

    private void CloseMemoWindow(MemoItem item)
    {
        foreach (var w in _openMemoWindows.ToList())
        {
            if (w.MemoItem.Id == item.Id)
            {
                w.Close();
            }
        }
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (!TryAcquireSingleton())
            return;

        _dbService = new DatabaseService();
        Task.Run(() => _dbService.InitializeAsync()).GetAwaiter().GetResult();
        _memoService = new MemoService(_dbService);

        RegisterMemoWindow = window =>
        {
            _openMemoWindows.Add(window);
            window.Closed += (_, _) => _openMemoWindows.Remove(window);
        };
        CloseMemoWindowForItem = item => CloseMemoWindow(item);

        StartIpcServer();
        RestorePinnedMemos();
        CreateTrayIcon();
    }

    private bool TryAcquireSingleton()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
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
            writer.Write("SHOW_MAIN");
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
                    if (msg == "SHOW_MAIN")
                    {
                        Dispatcher.Invoke(() =>
                        {
                            Views.MainWindow.ShowOrActivate(_memoService!);
                        });
                    }
                }
                catch { }
            }
        });
    }

    private void CreateTrayIcon()
    {
        _trayIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = LoadTrayIcon(),
            Text = "wee.Memo - 便笺管理",
            Visible = true
        };

        var startupMenu = new System.Windows.Forms.ToolStripMenuItem("开机自启");
        startupMenu.DropDownItems.Add("注册", null, (_, _) =>
        {
            AutoStartUpService.SetStartup();
            System.Windows.Forms.MessageBox.Show("已设置开机自启", "提示",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Information);
        });
        startupMenu.DropDownItems.Add("取消", null, (_, _) =>
        {
            AutoStartUpService.CancelStartup();
            System.Windows.Forms.MessageBox.Show("已取消开机自启", "提示",
                System.Windows.Forms.MessageBoxButtons.OK,
                System.Windows.Forms.MessageBoxIcon.Information);
        });
        startupMenu.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());

        var menu = new System.Windows.Forms.ContextMenuStrip();

        var newMemoItem = new System.Windows.Forms.ToolStripMenuItem("新建便笺");
        newMemoItem.Click += async (_, _) =>
        {
            await Dispatcher.InvokeAsync(async () =>
            {
                var item = new Models.MemoItem { ColorName = "Gray" };
                await _memoService!.InsertAsync(item);
                var window = new MemoWindow(item, _memoService);
                RegisterMemoWindow?.Invoke(window);
                window.Show();
            });
        };
        menu.Items.Add(newMemoItem);

        var showListItem = new System.Windows.Forms.ToolStripMenuItem("查看列表");
        showListItem.Click += (_, _) =>
        {
            Dispatcher.Invoke(() =>
            {
                Views.MainWindow.ShowOrActivate(_memoService!);
            });
        };
        menu.Items.Add(showListItem);

        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
        menu.Items.Add(startupMenu);
        menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());

        var exitItem = new System.Windows.Forms.ToolStripMenuItem("退出");
        exitItem.Click += async (_, _) =>
        {
            // Save all open memo windows
            foreach (var window in _openMemoWindows.ToList())
            {
                await Dispatcher.InvokeAsync(() => window.Close());
            }

            _trayIcon?.Dispose();
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
            Current.Shutdown();
        };
        menu.Items.Add(exitItem);

        _trayIcon.ContextMenuStrip = menu;
        _trayIcon.DoubleClick += (_, _) =>
        {
            Dispatcher.Invoke(() =>
            {
                Views.MainWindow.ShowOrActivate(_memoService!);
            });
        };
    }

    private System.Drawing.Icon LoadTrayIcon()
    {
        try
        {
            var iconPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", "memo.ico");
            if (File.Exists(iconPath))
                return new System.Drawing.Icon(iconPath);
        }
        catch { }
        return System.Drawing.SystemIcons.Application;
    }

    private void RestorePinnedMemos()
    {
        Task.Run(async () =>
        {
            var pinnedItems = await _memoService!.GetPinnedAsync();
            await Dispatcher.InvokeAsync(() =>
            {
                foreach (var item in pinnedItems)
                {
                    // Ensure window is within screen bounds
                    if (item.WindowLeft < -200 || item.WindowLeft > SystemParameters.VirtualScreenWidth + 200)
                        item.WindowLeft = 100;
                    if (item.WindowTop < -200 || item.WindowTop > SystemParameters.VirtualScreenHeight + 200)
                        item.WindowTop = 100;

                    var window = new MemoWindow(item, _memoService);
                    window.Show();
                    RegisterMemoWindow?.Invoke(window);
                }
            });
        });
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // 逐项保护：_trayIcon.Visible = false 在 OnExit 阶段会踩到 NotifyIcon 内部窗口已销毁的
        // NullReferenceException（实测崩在原来的第 227 行），而关闭路径上的异常直接终结进程。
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

        // 只有真正持有互斥体的实例才能释放，否则抛 ApplicationException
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
}

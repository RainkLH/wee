using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using NHotkey;
using NHotkey.Wpf;
using wee.Launcher.Controls;
using wee.Launcher.Models;
using wee.Launcher.Services;

namespace wee.Launcher;

public partial class MainWindow : Window
{
    private System.Windows.Threading.DispatcherTimer _typingTimer;
    private NotifyIconViewModel? _notifyIcon;
    private ClipboardService? _clipboardService;
    private Views.ClipboardHistoryWindow? _clipboardHistoryWindow;
    private readonly List<string> _hotkeyFailures = new();

    public MainWindow()
    {
        InitializeComponent();
        this.StateChanged += OnStateChanged;

        _typingTimer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(300)
        };
        _typingTimer.Tick += TypingTimer_Tick;

        AppListView.OnAppInfoSelected += AppListView_OnAppInfoSelected;

        // 旧版这两行没有任何 try/catch：Ctrl+Shift+V 极易被钉钉/有道词典等占用，
        // NHotkey 注册失败会抛异常 → 构造函数抛出 → 整个 Launcher 启动即崩（托盘、搜索框、
        // 置顶功能全部连坐）。三个热键里当初只有 Ctrl+Win+T 被 AlwaysOnTopService 保护了。
        RegisterGlobalHotkeys();

        this.Loaded += OnLoaded;
    }

    /// <summary>注册失败只记录并降级提示，绝不阻断启动。</summary>
    private void RegisterGlobalHotkeys()
    {
        TryRegisterHotkey("ToggleWindow", Key.Space, ModifierKeys.Alt, "Alt+Space", OnGlobalHotkey);
        TryRegisterHotkey("ClipboardHistory", Key.V, ModifierKeys.Control | ModifierKeys.Shift, "Ctrl+Shift+V", OnClipboardHistoryHotkey);
    }

    private void TryRegisterHotkey(string id, Key key, ModifierKeys modifiers, string display, EventHandler<HotkeyEventArgs> handler)
    {
        try
        {
            HotkeyManager.Current.AddOrReplace(id, key, modifiers, handler);
        }
        catch (HotkeyAlreadyRegisteredException)
        {
            _hotkeyFailures.Add($"{display}（已被其他程序占用）");
            SimpleLog.Warn($"全局热键 {display} 注册失败：已被其他程序占用");
        }
        catch (Exception ex)
        {
            _hotkeyFailures.Add($"{display}（{ex.Message}）");
            SimpleLog.Error($"全局热键 {display} 注册失败", ex);
        }
    }

    private void ReportHotkeyFailures()
    {
        if (_hotkeyFailures.Count == 0) return;

        var message = $"以下全局热键注册失败，对应功能不可用：\n\n· {string.Join("\n· ", _hotkeyFailures)}"
                    + "\n\n可能是其他程序占用了这些组合键。可在托盘菜单里改用其他方式，或释放冲突热键后重启 wee。";
        System.Windows.MessageBox.Show(message, "wee - 热键注册失败",
            MessageBoxButton.OK, MessageBoxImage.Warning);
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _notifyIcon = new NotifyIconViewModel(this);

        _clipboardService = new ClipboardService();
        _clipboardService.Start(this);

        _clipboardHistoryWindow = new Views.ClipboardHistoryWindow(_clipboardService);

        AlwaysOnTopService.Initialize();

        this.Hide();

        // 启动阶段失败的热键统一在这里提示一次（放在 Hide 之后，避免模态框挡住启动）
        ReportHotkeyFailures();
    }

    private void OnGlobalHotkey(object? sender, HotkeyEventArgs args)
    {
        ToggleVisible();
    }

    private void OnClipboardHistoryHotkey(object? sender, HotkeyEventArgs args)
    {
        if (_clipboardHistoryWindow?.Visibility == Visibility.Visible)
        {
            _clipboardHistoryWindow.Hide();
        }
        else
        {
            _clipboardHistoryWindow?.ShowPopup();
        }
    }

    public void ToggleVisible()
    {
        if (this.Visibility == Visibility.Visible && this.WindowState != WindowState.Minimized)
        {
            HideWindow();
        }
        else
        {
            ShowWindow();
        }
    }

    private void ShowWindow()
    {
        this.Show();
        this.WindowState = WindowState.Normal;
        this.Activate();
        SearchBox.Focus();
    }

    /// <summary>第二个实例启动时通过命名管道请求到这里：把主窗口呈现给用户。</summary>
    public void PresentFromSecondInstance() => ShowWindow();

    private void HideWindow()
    {
        this.Hide();
    }

    private void OnStateChanged(object? sender, EventArgs e)
    {
        if (this.WindowState == WindowState.Minimized)
            this.Hide();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        AlwaysOnTopService.Dispose();
        _clipboardService?.Dispose();
        _notifyIcon?.Dispose();
        base.OnClosing(e);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        _typingTimer.Stop();
        _typingTimer.Start();
    }

    private void TypingTimer_Tick(object? sender, EventArgs e)
    {
        _typingTimer.Stop();
        DoSearchAndRender(SearchBox.Text);
    }

    private void DoSearchAndRender(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            AppListView.DataSource = null;
            return;
        }
        var apps = AppRegister.Apps.Where(x => x.ShortKey.ToLower().Contains(text.ToLower())).ToList();
        AppListView.DataSource = apps;
    }

    private void SearchBox_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                SearchBox.Text = string.Empty;
                e.Handled = true;
            }
            else
            {
                HideWindow();
                e.Handled = true;
            }
            return;
        }

        if (e.Key == Key.Enter || e.Key == Key.Up || e.Key == Key.Down || e.Key == Key.Left || e.Key == Key.Right)
        {
            if (!string.IsNullOrEmpty(SearchBox.Text))
            {
                bool handled = AppListView.HandleKeyPress(e.Key);
                if (handled)
                {
                    e.Handled = true;
                    return;
                }
            }
        }
    }

    private void AppListView_OnAppInfoSelected(object? sender, AppInfo? e)
    {
        if (e == null) return;
        string err = AppRunner.RunApp(e);
        if (string.IsNullOrEmpty(err))
        {
            SearchBox.Text = string.Empty;
            DoSearchAndRender(string.Empty);
            HideWindow();
            return;
        }
        System.Windows.MessageBox.Show(err, "错误", MessageBoxButton.OK, MessageBoxImage.Error);
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            this.DragMove();
    }
}

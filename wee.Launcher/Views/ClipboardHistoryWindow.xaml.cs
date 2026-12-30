using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using wee.Launcher.Services;

namespace wee.Launcher.Views;

/// <summary>
/// 剪切板历史弹窗。用 Ctrl+Shift+V 在光标处呼出，回车/双击把选中项粘贴回呼出前的前台窗口。
/// </summary>
public partial class ClipboardHistoryWindow : Window
{
    /// <summary>实测尺寸不可用时的保守高度（对应 XAML 的 MaxHeight）。</summary>
    private const double FallbackHeight = 500;

    private readonly ClipboardService _clipboardService;

    /// <summary>呼出弹窗时的前台窗口——粘贴的唯一合法目标。</summary>
    private IntPtr _lastForegroundWindow = IntPtr.Zero;

    /// <summary>本次显示是否真正拿到过前台+键盘焦点。没拿到时不做"失活即关"，否则表现为一闪而过。</summary>
    private bool _hadKeyboardFocus;

    private DispatcherTimer? _fallbackCloseTimer;

    public ClipboardHistoryWindow(ClipboardService clipboardService)
    {
        InitializeComponent();
        _clipboardService = clipboardService;

        // 历史集合本身就是列表的数据源：不存在"UI 快照索引"与"内部列表索引"漂移
        HistoryList.ItemsSource = _clipboardService.History;
        _clipboardService.History.CollectionChanged += (_, _) => UpdateEmptyHint();
    }

    public void ShowPopup()
    {
        UpdateEmptyHint();

        // 每次呼出都留一行诊断：空列表到底是"这期间没复制过文本"还是"复制了但没抓到"，
        // 靠这行的 通知/补捕/非文本跳过/记录 四个计数就能区分（此前这里出问题全靠猜）
        SimpleLog.Info($"呼出剪切板历史：{_clipboardService.DescribeDiagnostics()}");

        // 必须在抢前台之前记录用户的目标窗口
        _lastForegroundWindow = NativeMethods.GetForegroundWindow();

        // 历史为空也要弹出（显示提示），旧版在这里静默 return，用户只看到"热键没反应"
        this.Show();
        this.UpdateLayout();

        PositionAtCursor();

        if (HistoryList.Items.Count > 0)
            HistoryList.SelectedIndex = 0;

        _hadKeyboardFocus = TryTakeFocus();
        if (!_hadKeyboardFocus)
            SimpleLog.Warn($"剪切板历史窗口未能取得前台焦点（目标窗口 hwnd={_lastForegroundWindow}），改用超时收起");
    }

    /// <summary>
    /// 在光标处定位，并钳制在"光标所在显示器"的工作区内。
    /// 修掉旧版三处问题：用主屏 WorkArea、用恒为 NaN 的 Height 做底部钳制（条件永不成立）、
    /// 以及把物理像素坐标当 DIP 用（非 100% 缩放时整窗偏移）。
    /// </summary>
    private void PositionAtCursor()
    {
        var cursor = System.Windows.Forms.Cursor.Position;
        var screenArea = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;

        var source = PresentationSource.FromVisual(this);
        var toDip = source?.CompositionTarget?.TransformFromDevice ?? System.Windows.Media.Matrix.Identity;

        var areaTopLeft = toDip.Transform(new System.Windows.Point(screenArea.Left, screenArea.Top));
        var areaBottomRight = toDip.Transform(new System.Windows.Point(screenArea.Right, screenArea.Bottom));
        var cursorDip = toDip.Transform(new System.Windows.Point(cursor.X, cursor.Y));

        double w = this.ActualWidth > 0 ? this.ActualWidth : this.Width;
        double h = this.ActualHeight > 0 ? this.ActualHeight : FallbackHeight;

        double left = cursorDip.X - w / 2;
        double top = cursorDip.Y - 20;

        left = Math.Min(left, areaBottomRight.X - w);
        left = Math.Max(left, areaTopLeft.X);
        top = Math.Min(top, areaBottomRight.Y - h);
        top = Math.Max(top, areaTopLeft.Y);

        this.Left = left;
        this.Top = top;
    }

    /// <summary>把前台和键盘焦点拿过来；被 Windows 前台锁拒绝时走 AttachThreadInput / SwitchToThisWindow 兜底。</summary>
    private bool TryTakeFocus()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        NativeMethods.TrySetForeground(hwnd);
        this.Activate();
        Keyboard.Focus(HistoryList);

        return this.IsActive && (HistoryList.IsKeyboardFocused || this.IsKeyboardFocused);
    }

    private void UpdateEmptyHint()
    {
        bool empty = _clipboardService.History.Count == 0;
        EmptyHint.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        HistoryList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
    }

    private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        // 挂在 Window 层：即使焦点没落进 ListBox（前台被别的窗口抢走时），方向键/回车仍然可用
        switch (e.Key)
        {
            case Key.Enter:
                if (HistoryList.SelectedItem != null)
                {
                    PasteSelected();
                    e.Handled = true;
                }
                break;

            case Key.Escape:
                CloseWindow();
                e.Handled = true;
                break;

            case Key.Up:
                MoveSelection(-1);
                e.Handled = true;
                break;

            case Key.Down:
                MoveSelection(1);
                e.Handled = true;
                break;

            case Key.Delete:
                RemoveSelected();
                e.Handled = true;
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        int count = HistoryList.Items.Count;
        if (count == 0) return;

        int index = HistoryList.SelectedIndex < 0
            ? 0
            : Math.Clamp(HistoryList.SelectedIndex + delta, 0, count - 1);

        HistoryList.SelectedIndex = index;
        HistoryList.ScrollIntoView(HistoryList.SelectedItem);
    }

    /// <summary>Delete 真正删除一条（旧版"删不掉"是因为写入剪切板会把它重新塞回历史顶部）。</summary>
    private void RemoveSelected()
    {
        int index = HistoryList.SelectedIndex;
        if (index < 0) return;

        _clipboardService.RemoveAt(index);
        if (HistoryList.Items.Count > 0)
            HistoryList.SelectedIndex = Math.Min(index, HistoryList.Items.Count - 1);
    }

    private void HistoryList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (HistoryList.SelectedItem != null)
        {
            PasteSelected();
            e.Handled = true;
        }
    }

    private void PasteSelected()
    {
        int index = HistoryList.SelectedIndex;
        if (index < 0 || HistoryList.SelectedItem is not string text) return;

        CloseWindow();

        // 粘贴后**保留并置顶**（与 Win+V / Ditto 一致）：同一段内容连续贴到多处是高频操作，
        // 用完即删会逼人回原处重新复制。真要清掉某条用 Delete 键。
        // 另外必须声明"接下来那次剪切板变更是我自己写的"，否则 SetDataObject 触发的监听
        // 会在历史里插出一条重复记录（表现为"删了又回来"）。
        _clipboardService.MoveToTop(index);
        _clipboardService.SuppressNextChange(text);

        if (!TryWriteToClipboard(text))
        {
            SimpleLog.Warn("写入剪切板失败，放弃粘贴");
            return;
        }

        SimulatePaste();
    }

    private static bool TryWriteToClipboard(string text)
    {
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                // copy=true：以 OleSetClipboard 复制模式提交，比 SetText 更能扛住别的进程的独占
                System.Windows.Clipboard.SetDataObject(text, true);
                return true;
            }
            catch (Exception ex)
            {
                if (attempt == 3)
                {
                    SimpleLog.Error("写入剪切板失败（重试 3 次）", ex);
                    return false;
                }
                System.Threading.Thread.Sleep(30);
            }
        }

        return false;
    }

    private async void SimulatePaste()
    {
        // 等自己的窗口真正消失、前台交接完成
        await Task.Delay(120);

        var target = _lastForegroundWindow;
        if (target == IntPtr.Zero || !NativeMethods.IsWindow(target))
        {
            SimpleLog.Warn($"目标窗口已不存在（hwnd={target}），放弃模拟粘贴");
            return;
        }

        // 关键改动：切不回目标窗口就绝不发 Ctrl+V。
        // 旧版不检查返回值，于是按键打进了"当前碰巧在前台的那个窗口"（例如置顶高亮边框），
        // 表现为"粘贴到别的地方去了"或"什么都没发生"。
        if (!NativeMethods.TrySetForeground(target))
        {
            SimpleLog.Warn($"无法切回目标窗口（hwnd={target}，当前前台={NativeMethods.GetForegroundWindow()}），放弃模拟粘贴");
            return;
        }

        // 轮询等前台真的落到目标窗口（最多 400ms），比旧版固定 50ms 可靠
        for (int i = 0; i < 8 && NativeMethods.GetForegroundWindow() != target; i++)
            await Task.Delay(50);

        if (NativeMethods.GetForegroundWindow() != target)
        {
            SimpleLog.Warn($"前台被其他窗口抢占（hwnd={NativeMethods.GetForegroundWindow()}），放弃模拟粘贴");
            return;
        }

        if (!NativeMethods.SendCtrlV())
            SimpleLog.Warn("SendInput 注入 Ctrl+V 未被完全接受");
    }

    private void Window_Deactivated(object? sender, EventArgs e)
    {
        if (!_hadKeyboardFocus)
        {
            // 没拿到过焦点：此刻的 Deactivated 只是"抢前台失败"的回声，立即 Hide 就成了一闪而过。
            // 给它 1.5 秒可见时间（鼠标仍可双击选取），再收掉。
            _fallbackCloseTimer ??= CreateFallbackCloseTimer();
            _fallbackCloseTimer.Stop();
            _fallbackCloseTimer.Start();
            return;
        }

        // 推迟到本轮输入/布局结束再判定，避免 Show 过程中一次瞬时失活就把窗口关掉
        Dispatcher.BeginInvoke(() =>
        {
            if (this.IsVisible && !this.IsActive &&
                !HistoryList.IsKeyboardFocused && !this.IsKeyboardFocused)
            {
                CloseWindow();
            }
        }, DispatcherPriority.ApplicationIdle);
    }

    private DispatcherTimer CreateFallbackCloseTimer()
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            _hadKeyboardFocus = false;
            CloseWindow();
        };
        return timer;
    }

    private void CloseWindow()
    {
        _fallbackCloseTimer?.Stop();
        _hadKeyboardFocus = false;
        this.Hide();
    }
}

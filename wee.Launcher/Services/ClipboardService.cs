using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;

namespace wee.Launcher.Services;

/// <summary>
/// 剪切板监控服务：监听系统剪切板变化，记录文本内容（最多 <see cref="MaxRecords"/> 条），
/// 并持久化到 <c>%LocalAppData%\wee\clipboard_history.json</c>，重启后历史不丢。
///
/// 实现要点（相对旧版的改动）：
/// - 用 <see cref="NativeMethods.AddClipboardFormatListener"/> + WM_CLIPBOARDUPDATE，
///   不再走 SetClipboardViewer 查看器链：不需要向下一个窗口同步 SendMessage（旧版会在上游
///   窗口挂死时把本程序的 UI 线程一起卡死），也不受别的程序摘链不完整的影响。
/// - 历史记录本身就是 UI 绑定源（<see cref="ObservableCollection{T}"/>），不存在"UI 快照
///   索引与内部列表索引漂移"导致的删错项。
/// - 读取剪切板失败（被其他进程独占）会重试并记日志，不再静默丢弃。
/// - **双通道捕获**：`WM_CLIPBOARDUPDATE` 为主，1 秒一次的 `GetClipboardSequenceNumber` 轮询为兜底。
///   通知是系统按 window station 投递的，个别环境（远程会话、安全软件、桌面切换等）下可能收不到；
///   序列号是进程无关的全局计数，只要剪切板真变了它就会变。轮询发现"序列号变了但一次通知都没收到"
///   时补捕并告警，保证不漏记录，也让故障能被日志区分出来。
/// - 计数（通知次数/补捕次数/非文本跳过次数/记录次数）通过 <see cref="DescribeDiagnostics"/>
///   输出，弹窗呼出时会打一行——空列表到底是"没复制过"还是"复制了没抓到"，一眼可分。
/// </summary>
public class ClipboardService : IDisposable
{
    private const int MaxRecords = 50;
    private const int ReadRetryCount = 3;
    private const int ReadRetryDelayMs = 20;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly ObservableCollection<string> _history = new();
    private HwndSource? _hwndSource;
    private IntPtr _listenerHwnd;
    private DispatcherTimer? _saveTimer;
    private DispatcherTimer? _pollTimer;
    private bool _dirty;
    private bool _disposed;

    /// <summary>上一次看到的剪切板代数，用于轮询兜底。</summary>
    private uint _lastSequence;

    /// <summary>最近一次轮询时已知的通知数，用来判断"这次变化有没有对应的通知"。</summary>
    private long _notifyCountAtLastPoll;

    private bool _warnedMissingNotify;

    /// <summary>本程序自己写入剪切板的内容，下一次变更应当被忽略（粘贴不该产生新记录）。</summary>
    private string? _suppressedContent;

    /// <summary>
    /// 剪切板历史记录（从新到旧）。直接作为列表控件的 ItemsSource——仅允许 UI 线程访问。
    /// </summary>
    public ObservableCollection<string> History => _history;

    /// <summary>收到 WM_CLIPBOARDUPDATE 的次数。</summary>
    public long NotificationCount { get; private set; }

    /// <summary>靠轮询兜底补上的捕获次数（正常情况下应为 0）。</summary>
    public long PollCatchUpCount { get; private set; }

    /// <summary>剪切板变更但不是文本（图片/文件列表等）被跳过的次数。</summary>
    public long NonTextChangeCount { get; private set; }

    /// <summary>真正写进历史的次数。</summary>
    public long CapturedCount { get; private set; }

    /// <summary>一行说清"为什么是空的"，供日志使用。</summary>
    public string DescribeDiagnostics() =>
        $"历史 {History.Count} 条｜通知 {NotificationCount} 次｜轮询补捕 {PollCatchUpCount} 次｜非文本跳过 {NonTextChangeCount} 次｜记录 {CapturedCount} 次";

    private static string HistoryFilePath =>
        Path.Combine(SimpleLog.DataDirectory, "clipboard_history.json");

    /// <summary>启动剪切板监听，需要在窗口句柄创建后（Loaded 之后）调用。</summary>
    public void Start(Window window)
    {
        var helper = new WindowInteropHelper(window);
        if (helper.Handle == IntPtr.Zero)
        {
            SimpleLog.Warn("ClipboardService.Start 在窗口句柄创建前被调用，监听未启动");
            return;
        }

        _listenerHwnd = helper.Handle;
        _hwndSource = HwndSource.FromHwnd(_listenerHwnd);
        if (_hwndSource == null)
        {
            // 关键：hook 挂不上就永远收不到剪切板消息，而旧版用 ?. 把这个失败彻底吞掉了
            SimpleLog.Error("HwndSource.FromHwnd 返回 null，WndProc 无法挂载——剪切板历史将完全收不到任何变更");
        }
        else
        {
            _hwndSource.AddHook(WndProc);
        }

        bool listenerOk = NativeMethods.AddClipboardFormatListener(_listenerHwnd);
        if (!listenerOk)
        {
            SimpleLog.Error($"AddClipboardFormatListener 失败（Win32 error {System.Runtime.InteropServices.Marshal.GetLastWin32Error()}），剪切板历史不可用");
        }

        _lastSequence = NativeMethods.GetClipboardSequenceNumber();
        SimpleLog.Info($"剪切板监听启动：hwnd={_listenerHwnd}，HwndSource={(_hwndSource == null ? "NULL" : "ok")}，listener={listenerOk}，起始序列号={_lastSequence}");

        Load();

        // 写盘节流：连续复制时不要每条都落盘
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer!.Stop();
            if (_dirty) { Save(); _dirty = false; }
        };

        // 轮询兜底：通知没来也能捕获。代价是一次 user32 调用，可以忽略
        _pollTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _pollTimer.Tick += PollTick;
        _pollTimer.Start();
    }

    private void PollTick(object? sender, EventArgs e)
    {
        if (_disposed) return;

        uint seq = NativeMethods.GetClipboardSequenceNumber();
        if (seq == _lastSequence) return;

        // 序列号变了：判断这次变化有没有对应的通知
        if (NotificationCount == _notifyCountAtLastPoll)
        {
            PollCatchUpCount++;
            if (!_warnedMissingNotify)
            {
                _warnedMissingNotify = true;
                SimpleLog.Warn($"剪切板已变化（序列号 {_lastSequence}→{seq}）但没有收到任何 WM_CLIPBOARDUPDATE，已启用轮询兜底捕获；后续同类情况不再重复告警");
            }
            OnClipboardChanged("轮询");
        }
        else
        {
            // 通知已经处理过了（WndProc 里也会刷新 _lastSequence），这里只对齐计数器
            _lastSequence = seq;
        }

        _notifyCountAtLastPoll = NotificationCount;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // 本 hook 已在 UI 线程上，直接同步读取即可；不再 BeginInvoke 推迟到下一帧
        // （旧版的推迟会让"读到的剪切板内容"和"消息对应的时刻"错位）。
        if (msg == NativeMethods.WM_CLIPBOARDUPDATE)
        {
            NotificationCount++;
            SimpleLog.Debug($"收到 WM_CLIPBOARDUPDATE（第 {NotificationCount} 次，历史条数={_history.Count}）");
            OnClipboardChanged("事件");
        }
        return IntPtr.Zero;
    }

    private void OnClipboardChanged(string trigger)
    {
        if (_disposed) return;

        // 无论这次结果如何，都对齐序列号，避免轮询把同一次变化再处理一遍
        _lastSequence = NativeMethods.GetClipboardSequenceNumber();

        if (!TryReadClipboardText(out var text))
        {
            NonTextChangeCount++;
            SimpleLog.Info($"剪切板变更[{trigger}]但拿不到文本（非文本内容或读取失败），跳过（{_history.Count} 条）");
            return;
        }

        // 自己粘贴时写入的内容不算新记录。换行符在写读之间可能被改写，所以按规范化形式比对，
        // 否则抑制会失效、被粘贴的条目重新出现在历史顶部。
        if (_suppressedContent != null)
        {
            var expected = _suppressedContent;
            _suppressedContent = null;
            if (Normalize(text) == Normalize(expected))
            {
                SimpleLog.Debug($"跳过自己粘贴写入的内容[{trigger}]");
                return;
            }
        }

        // 去重：与最新一条相同则跳过
        if (_history.Count > 0 && _history[0] == text)
        {
            SimpleLog.Debug($"与最新一条相同，跳过[{trigger}]：{Preview(text)}");
            return;
        }

        _history.Insert(0, text);
        CapturedCount++;
        while (_history.Count > MaxRecords)
            _history.RemoveAt(_history.Count - 1);

        // INFO 级：这条日志是判断"功能到底有没有在抓"的唯一凭据，不能只在 DEBUG 下可见
        SimpleLog.Info($"记录剪切板[{trigger}]：{Preview(text)}（共 {_history.Count} 条）");

        _dirty = true;
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    /// <summary>日志用的单行摘要：压掉换行/制表（转成可见的 \n），截断到 30 字。</summary>
    private static string Preview(string text)
    {
        var oneLine = text.Replace("\r\n", "\\n").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", " ");
        if (oneLine.Length > 30) oneLine = oneLine[..30] + "…";
        return $"{oneLine}（{text.Length} 字）";
    }

    private static string Normalize(string value) => value.Replace("\r\n", "\n").TrimEnd('\n');

    /// <summary>
    /// 读剪切板文本。剪切板是排他锁资源，被别的进程占着时会抛 ExternalException，
    /// 这是常态而非异常——重试几次，仍失败就记日志（旧版是 catch 后什么都不留，导致无法排查）。
    /// </summary>
    private static bool TryReadClipboardText(out string text)
    {
        text = string.Empty;

        for (int attempt = 1; attempt <= ReadRetryCount; attempt++)
        {
            try
            {
                if (!System.Windows.Clipboard.ContainsText()) return false;

                var current = System.Windows.Clipboard.GetText();
                if (string.IsNullOrEmpty(current)) return false;

                text = current;
                return true;
            }
            catch (Exception ex)
            {
                if (attempt == ReadRetryCount)
                {
                    SimpleLog.Warn($"读取剪切板失败（重试 {ReadRetryCount} 次）：{ex.GetType().Name}: {ex.Message}");
                    return false;
                }
                System.Threading.Thread.Sleep(ReadRetryDelayMs);
            }
        }

        return false;
    }

    /// <summary>
    /// 声明"下一次剪切板变更是我自己写入的 <paramref name="content"/>，不要当成新记录"。
    /// 粘贴前调用，避免被粘贴的内容重新出现在历史顶部。
    /// </summary>
    public void SuppressNextChange(string content)
    {
        _suppressedContent = content;
    }

    /// <summary>
    /// 把某一条移到历史顶部（粘贴后调用：内容保留，只调顺序）。
    /// 按索引而不是按内容定位——历史里同一段文字可能出现多次（去重只比最新一条），
    /// 按内容找会永远置顶最上面那份，语义不对。
    /// </summary>
    public void MoveToTop(int index)
    {
        if (index <= 0 || index >= _history.Count) return;

        var item = _history[index];
        _history.RemoveAt(index);
        _history.Insert(0, item);

        _dirty = true;
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    /// <summary>删除一条历史记录（UI 直接对 <see cref="History"/> 操作，索引天然一致）。</summary>
    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _history.Count) return;
        _history.RemoveAt(index);
        _dirty = true;
        _saveTimer?.Stop();
        _saveTimer?.Start();
    }

    public void Clear()
    {
        _history.Clear();
        Save();
    }

    #region 持久化

    private void Load()
    {
        try
        {
            var path = HistoryFilePath;
            if (!File.Exists(path)) return;

            var items = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(path));
            if (items == null) return;

            foreach (var item in items)
            {
                if (!string.IsNullOrEmpty(item) && !_history.Contains(item))
                    _history.Add(item);
                if (_history.Count >= MaxRecords) break;
            }

            if (_history.Count > 0)
                SimpleLog.Info($"剪切板历史已恢复 {_history.Count} 条");
        }
        catch (Exception ex)
        {
            // 文件损坏不影响启动，从空历史继续
            SimpleLog.Error("剪切板历史读取失败，将以空历史启动", ex);
        }
    }

    private void Save()
    {
        try
        {
            File.WriteAllText(HistoryFilePath, JsonSerializer.Serialize(_history.ToList(), JsonOptions));
            _dirty = false;
            SimpleLog.Debug($"剪切板历史已保存 {_history.Count} 条");
        }
        catch (Exception ex)
        {
            SimpleLog.Error("剪切板历史保存失败", ex);
        }
    }

    #endregion

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _saveTimer?.Stop();
        _pollTimer?.Stop();
        if (_dirty) Save();

        SimpleLog.Info($"剪切板监听停止：{DescribeDiagnostics()}");

        if (_listenerHwnd != IntPtr.Zero)
            NativeMethods.RemoveClipboardFormatListener(_listenerHwnd);

        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
    }
}

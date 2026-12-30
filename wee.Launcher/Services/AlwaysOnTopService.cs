using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using NHotkey;
using NHotkey.Wpf;
using wee.Launcher.Views;

namespace wee.Launcher.Services;

public static class AlwaysOnTopService
{
    private static readonly Dictionary<IntPtr, HighlighterWindow> _activeHighlighters = new();

    public static void Initialize()
    {
        try
        {
            HotkeyManager.Current.AddOrReplace("AlwaysOnTop", Key.T, ModifierKeys.Control | ModifierKeys.Windows, OnAlwaysOnTopHotkey);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"全局热键 Ctrl+Win+T 注册失败：{ex.Message}\n\n可能原因：该热键已被其他程序占用。", "wee - 热键注册失败", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static void OnAlwaysOnTopHotkey(object? sender, HotkeyEventArgs args)
    {
        ToggleAlwaysOnTop();
    }

    public static void ToggleAlwaysOnTop()
    {
        // 顺手回收目标已销毁的孤儿边框，避免残留的透明 Topmost 窗口一直压在屏幕上
        CleanupDestroyedTargets();

        IntPtr hwnd = ResolveTargetWindow(NativeMethods.GetForegroundWindow());
        if (hwnd == IntPtr.Zero) return;

        int exStyle = NativeMethods.GetWindowLong(hwnd, NativeMethods.GWL_EXSTYLE);
        bool isTopMost = (exStyle & NativeMethods.WS_EX_TOPMOST) == NativeMethods.WS_EX_TOPMOST;

        if (isTopMost)
        {
            RemoveTopMost(hwnd);
        }
        else
        {
            SetTopMost(hwnd);
        }
    }

    /// <summary>
    /// 把"当前前台窗口"换算成真正该操作的目标窗口，返回 Zero 表示什么都不做。
    /// 旧版只排除 MainWindow，于是：给高亮边框自己再加一层边框（边框套边框）、
    /// 也会把剪切板历史弹窗/应用管理窗口当成目标去置顶。
    /// </summary>
    private static IntPtr ResolveTargetWindow(IntPtr foreground)
    {
        if (foreground == IntPtr.Zero || !NativeMethods.IsWindow(foreground))
            return IntPtr.Zero;

        if (!NativeMethods.IsOwnWindow(foreground))
            return foreground;

        // 前台落在 wee 自己身上：若它正是某个边框窗口，就把操作纠正到它高亮的那个真实目标
        foreach (var pair in _activeHighlighters)
        {
            var borderHandle = new WindowInteropHelper(pair.Value).Handle;
            if (borderHandle == foreground)
                return pair.Key;
        }

        SimpleLog.Info($"忽略 wee 自身窗口（hwnd={foreground}）的置顶请求");
        return IntPtr.Zero;
    }

    /// <summary>
    /// Tray menu action: primary purpose is cleaning up orphaned highlighters
    /// whose target windows have been destroyed. Only if no orphans exist,
    /// cancels the first valid topmost window as a convenience.
    /// </summary>
    public static void CancelCurrentTopMost()
    {
        var destroyedHandles = _activeHighlighters.Keys
            .Where(hwnd => !NativeMethods.IsWindow(hwnd))
            .ToList();

        // Priority: clean up orphaned highlighters first
        if (destroyedHandles.Count > 0)
        {
            foreach (var hwnd in destroyedHandles)
            {
                RemoveHighlighter(hwnd);
            }
            return;
        }

        // No orphans — cancel the first valid topmost window
        if (_activeHighlighters.Count == 0) return;

        var first = _activeHighlighters.FirstOrDefault();
        RemoveTopMost(first.Key);
    }

    private static void SetTopMost(IntPtr hwnd)
    {
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_TOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

        if (_activeHighlighters.ContainsKey(hwnd)) return;

        var highlighter = new HighlighterWindow(hwnd);
        highlighter.Closed += Highlighter_Closed;
        highlighter.Show();
        _activeHighlighters[hwnd] = highlighter;
    }

    private static void RemoveTopMost(IntPtr hwnd)
    {
        NativeMethods.SetWindowPos(hwnd, NativeMethods.HWND_NOTOPMOST, 0, 0, 0, 0,
            NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

        RemoveHighlighter(hwnd);
    }

    private static void RemoveHighlighter(IntPtr hwnd)
    {
        if (!_activeHighlighters.TryGetValue(hwnd, out var highlighter)) return;

        // 先摘表再关闭：旧版写的 highlighter.Closed -= Highlighter_Closed 退订的是一个 lambda
        // （根本退不掉），于是 Closed 回调会再对同一个 key Remove 一次
        _activeHighlighters.Remove(hwnd);
        highlighter.Closed -= Highlighter_Closed;
        highlighter.Close();
    }

    private static void Highlighter_Closed(object? sender, EventArgs e)
    {
        // Find the highlighter by instance and remove it
        if (sender is HighlighterWindow highlighter)
        {
            var entry = _activeHighlighters.FirstOrDefault(kv => kv.Value == highlighter);
            if (entry.Key != IntPtr.Zero)
            {
                _activeHighlighters.Remove(entry.Key);
            }
        }
    }

    /// <summary>
    /// Remove highlighters whose target windows have been destroyed.
    /// </summary>
    private static void CleanupDestroyedTargets()
    {
        var destroyedHandles = _activeHighlighters.Keys
            .Where(hwnd => !NativeMethods.IsWindow(hwnd))
            .ToList();

        foreach (var hwnd in destroyedHandles)
        {
            RemoveHighlighter(hwnd);
        }
    }

    public static void Dispose()
    {
        var handles = _activeHighlighters.Keys.ToList();
        foreach (var hwnd in handles)
        {
            RemoveHighlighter(hwnd);
        }

        HotkeyManager.Current.Remove("AlwaysOnTop");
    }
}
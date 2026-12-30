using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
// 本项目命名空间就是 wee.Guid：在里面裸写 Guid 会被解析成命名空间 wee.Guid 而不是类型
// （CS0118 "Guid 是命名空间但被当作类型使用"），所以给类型起别名，也免得每处都写全限定。
using GuidType = global::System.Guid;

namespace wee.Guid;

public partial class MainWindow : Window
{
    /// <summary>
    /// 同一个 GUID 的几种常用写法。Guid.ToString 的格式符：
    /// D = 带连字符（默认）、B = 连字符 + 花括号、N = 无连字符；大写一律 ToUpperInvariant。
    /// 没放 P（圆括号，只在不老的 COM/注册表写法里见），要的话在这儿加一行就够。
    /// </summary>
    private static readonly (string Label, Func<GuidType, string> Format)[] Formats =
    {
        ("小写 · 带 -", g => g.ToString("D")),
        ("大写 · 带 -", g => g.ToString("D").ToUpperInvariant()),
        ("小写 · 花括号", g => g.ToString("B")),
        ("大写 · 花括号", g => g.ToString("B").ToUpperInvariant()),
        ("小写 · 无 -", g => g.ToString("N")),
        ("大写 · 无 -", g => g.ToString("N").ToUpperInvariant()),
    };

    private readonly ObservableCollection<GuidRow> _rows = new();
    private int _statusToken;

    public MainWindow()
    {
        InitializeComponent();
        RowList.ItemsSource = _rows;
        Regenerate();   // 打开就有一个现成的 GUID，不用先点一下
    }

    private void Regenerate()
    {
        var guid = GuidType.NewGuid();
        _rows.Clear();
        foreach (var (label, format) in Formats)
        {
            _rows.Add(new GuidRow(label, format(guid)));
        }

        StatusText.Text = "";
    }

    private void RegenerateButton_Click(object sender, RoutedEventArgs e) => Regenerate();

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: GuidRow row }) return;

        // 提示里只写格式名、不重复制一遍 GUID：探针实测带 38 字符值的提示要 471.9 宽，
        // 状态列只有 368，非但显示不全还得把窗口撑到 656 那样宽。值就在上一行明摆着。
        StatusText.Text = TryCopyToClipboard(row.Value)
            ? $"已复制：{row.Label}"
            : "剪切板被其他程序占着，稍等一下再点复制";

        ClearStatusLater();
    }

    /// <summary>
    /// 剪切板是全局独占资源，别的进程正开着时会抛异常，重试三次是常态而不是异常路径
    /// （wee.Launcher 的剪切板历史也是这么处理的）。
    /// </summary>
    private static bool TryCopyToClipboard(string text)
    {
        for (int i = 0; i < 3; i++)
        {
            try
            {
                Clipboard.SetText(text);
                return true;
            }
            catch
            {
                System.Threading.Thread.Sleep(20);
            }
        }

        return false;
    }

    private async void ClearStatusLater()
    {
        int token = ++_statusToken;
        await Task.Delay(2500);
        // 期间又生成/又复制过一次就别把新提示擦掉
        if (token == _statusToken) StatusText.Text = "";
    }

    /// <summary>
    /// 点进文本的手感全在这三个处理器里，为什么不是一句 GotFocus → SelectAll 就完事：
    /// 真机上"先全选、马上又掉全选（闪一下）"——GotFocus 里那次 SelectAll 确实执行了，
    /// 但紧接着 TextBox 自己处理这次鼠标输入（放光标 / 进入拖选模式）会把选区收成空，
    /// 全选只活了一帧。所以"没聚焦过的那一下"直接由我们接管：自己 Focus + SelectAll，
    /// 不给它放光标的机会；已经聚焦的框、双击、三击整个交回原生，选词/选行/拖选局部照旧。
    /// </summary>
    private Point _pressPos;
    private bool _pressDragged;

    /// <summary>键盘（Tab）聚焦走这里；鼠标那条路径由下面的 PreviewMouseLeftButtonDown 接管。</summary>
    private void ValueBox_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox box) box.SelectAll();
    }

    private void ValueBox_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox box) return;

        _pressPos = e.GetPosition(box);
        _pressDragged = false;

        // 双击选词、三击选行、以及"已经聚焦后再点一下放光标"——都留给原生
        if (e.ClickCount != 1 || box.IsKeyboardFocused) return;

        box.Focus();
        box.SelectAll();
        e.Handled = true;
    }

    private void ValueBox_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not TextBox box) return;

        var p = e.GetPosition(box);
        if (Math.Abs(p.X - _pressPos.X) > SystemParameters.MinimumHorizontalDragDistance ||
            Math.Abs(p.Y - _pressPos.Y) > SystemParameters.MinimumVerticalDragDistance)
        {
            _pressDragged = true;   // 真在拖选就别再用全选覆盖用户的选区
        }
    }

    private void ValueBox_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is not TextBox box || _pressDragged || e.ClickCount != 1) return;

        // 兜底：即使这次按下没被我们接管（比如已聚焦时的一下普通点击），松手仍是整段选中，
        // 保证"点一下 = 全选"在任何一条路径上都成立。
        box.SelectAll();
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
    }

    /// <summary>无边框窗体唯一的移动方式。必须确认左键确实按着，否则 DragMove 会抛。</summary>
    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }
}

/// <summary>一行：格式名 + 该格式下的文本（record 的 positional 属性正好给 DataTemplate 绑）。</summary>
public sealed record GuidRow(string Label, string Value);

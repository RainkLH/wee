using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using wee.Calculaper.Controls;

namespace wee.Calculaper;

public partial class MainWindow : Window
{
    private bool _isPinned = false;

    public MainWindow()
    {
        InitializeComponent();

        Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        // 首格的聚焦交给 AddNewCalcCell 里的 Loaded 回调，这里不再手动 BeginInvoke
        AddNewCalcCell("");
    }

    private void AddNewCalcCell(string initialExpression)
    {
        var cell = new CalcCell(initialExpression);
        cell.RequestNewCell += OnRequestNewCell;
        CalcPanel.Children.Add(cell);

        // 新格必须等它 Loaded 之后再聚焦。用独立 WPF 探针（同样的
        // Window(WindowStyle=None) + ScrollViewer + StackPanel + UserControl(Focusable=False) + TextBox
        // 结构）实测：刚 Children.Add 完就调 TextBox.Focus()，**返回的就是 false**，
        // 焦点原地不动（元素还没 measure/arrange、不在可聚焦状态）；把同一句挪进
        // 该格的 Loaded（Loaded 由布局过程触发，Add 之后挂也一定还会发）就成功。
        // 对照：聚焦一个早已布局好的格子（老格回车的 FocusNextCell 路径）始终为 true，
        // 所以症状只出现在"刚创建的那一格"。
        // ScrollToEnd 顺带一起挪：同步调用时 ExtentHeight 还是上一轮的值（实测
        // 1554.4 vs 布局后 1593.3），不过 ScrollViewer 布局完会自己补到底，
        // 所以滚动只是"不精确"，真正坏掉的是焦点。
        void ScrollAndFocus()
        {
            if (CalcPanel.Parent is ScrollViewer sv)
            {
                sv.ScrollToEnd();
            }

            cell.FocusExpression();
        }

        if (cell.IsLoaded) ScrollAndFocus(); // 探针实测 Add 之后 IsLoaded 仍为 false，留个保险
        else cell.Loaded += (_, _) => ScrollAndFocus();
    }

    private void OnRequestNewCell(CalcCell sender, string result)
    {
        // 提交"当前已存在的所有格"，包括按下回车的那一格——新格还没 Add 进来，
        // 所以 Add 完之后唯一未提交的就是它，正好符合设计稿"回车只在末格产生新格，
        // 老格回车只把光标移到下一格末尾"。此前写成 c != sender，导致 sender 永远
        // 保持未提交：回头点上面某格再按回车，会在列表最底部多插出一格。
        foreach (var child in CalcPanel.Children)
        {
            if (child is CalcCell c)
            {
                c.SetCommitted();
            }
        }

        AddNewCalcCell(result);
    }

    private void DragArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            this.DragMove();
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        _isPinned = !_isPinned;
        this.Topmost = _isPinned;

        var grid = (Grid)((Button)sender).Parent;
        var border = (Border)grid.Parent;
        if (_isPinned)
        {
            border.Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromArgb(0x3A, 0x3A, 0x4A, 0xFF));
        }
        else
        {
            border.Background = (System.Windows.Media.Brush)FindResource("BgMediumBrush");
        }
    }

    private void HelpButton_Click(object sender, RoutedEventArgs e)
    {
        var helpWindow = new HelpWindow();
        helpWindow.Owner = this;
        helpWindow.ShowDialog();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        this.Close();
    }
}
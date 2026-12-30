using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace wee.Calculaper.Controls;

public partial class CalcCell : UserControl
{
    private bool _isCommitted = false;

    public event Action<CalcCell, string>? RequestNewCell;

    public CalcCell(string initialExpression)
    {
        InitializeComponent();
        _suppressTextChanged = true;
        ExpressionBox.Text = initialExpression;
        _suppressTextChanged = false;
        // Evaluate initial expression if non-empty
        if (!string.IsNullOrWhiteSpace(initialExpression))
            ResultText.Text = CalcEngine.Evaluate(initialExpression);

        // 当前格的可见标识（竖条 + 背景微亮）绑在 ExpressionBox 自己的键盘焦点事件上：
        // UserControl 根是 Focusable="False"，绑在格子上永远不会触发。
        ExpressionBox.GotKeyboardFocus += (_, _) => SetActiveVisual(true);
        ExpressionBox.LostKeyboardFocus += (_, _) => SetActiveVisual(false);
    }

    private bool _suppressTextChanged = false;

    public void FocusExpression()
    {
        // 单这一个调用就够：探针实测在 Loaded 之后 ExpressionBox.Focus() 返回 true
        // 且 IsKeyboardFocused==true，不需要额外的 Keyboard.Focus（多余，已去掉）。
        // 真正的前提是调用时机——元素没 Loaded 时它必然返回 false。
        ExpressionBox.Focus();
        ExpressionBox.SelectionStart = ExpressionBox.Text.Length;
        ExpressionBox.SelectionLength = 0;
    }

    /// <summary>
    /// 点在内边距、结果行等非 TextBox 区域时也激活本格。
    /// 点在 TextBox 上时它自己已经把 MouseLeftButtonDown 标成 Handled，
    /// 根本不会冒泡到这个 handler，所以不需要判断命中源，原生点选/拖选照旧。
    /// </summary>
    private void Cell_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        FocusExpression();
        e.Handled = true;
    }

    private void SetActiveVisual(bool active)
    {
        ActiveBar.Visibility = active ? Visibility.Visible : Visibility.Collapsed;
        CellBorder.Background = (Brush)FindResource(active ? "BgSelectedBrush" : "BgMediumBrush");
    }

    public void SetCommitted()
    {
        _isCommitted = true;
    }

    private void ExpressionBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressTextChanged) return;
        var result = CalcEngine.Evaluate(ExpressionBox.Text);
        ResultText.Text = result;
    }

    private void ExpressionBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;

            var result = ResultText.Text;
            var expression = ExpressionBox.Text.Trim();

            // If expression and result are the same (pure number), or calculation failed, don't create new cell
            if (result == "Incorrect" || result == "" || expression == result)
            {
                // Move focus to next cell's text end
                FocusNextCell();
                return;
            }

            if (_isCommitted)
            {
                // Committed cells: Enter just moves focus to next cell
                FocusNextCell();
                return;
            }

            // Create new cell with result as initial expression
            RequestNewCell?.Invoke(this, result);
        }
    }

    private void FocusNextCell()
    {
        if (Parent is Panel panel)
        {
            var index = panel.Children.IndexOf(this);
            if (index >= 0 && index < panel.Children.Count - 1)
            {
                var nextCell = panel.Children[index + 1] as CalcCell;
                if (nextCell != null)
                {
                    nextCell.FocusExpression();
                }
            }
        }
    }
}
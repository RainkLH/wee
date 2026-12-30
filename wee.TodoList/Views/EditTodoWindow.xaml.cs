using System.Windows;
using System.Windows.Input;

namespace wee.TodoList.Views;

public partial class EditTodoWindow : Window
{
    public EditTodoWindow()
    {
        InitializeComponent();
        Loaded += (s, e) =>
        {
            var workArea = SystemParameters.WorkArea;
            Left = workArea.Left + (workArea.Width - Width) / 2;
            Top = workArea.Top + (workArea.Height - Height) / 2;
        };
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2) return;
        DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        (DataContext as ViewModels.EditTodoViewModel)?.CancelCommand.Execute(null);
    }
}

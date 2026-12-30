namespace wee.Memo.Views;

public partial class ConfirmDialog : Window
{
    public bool Result { get; private set; }

    public ConfirmDialog(string message, string title = "确认")
    {
        InitializeComponent();
        TitleText.Text = title;
        MessageText.Text = message;
    }

    public static async Task<bool> ShowAsync(Window? owner, string message, string title = "确认")
    {
        var dialog = new ConfirmDialog(message, title);
        if (owner != null && owner.IsVisible)
            dialog.Owner = owner;
        else if (Application.Current.MainWindow != null && Application.Current.MainWindow.IsVisible)
            dialog.Owner = Application.Current.MainWindow;
        await Application.Current.Dispatcher.InvokeAsync(() => { });
        var tcs = new TaskCompletionSource<bool>();
        dialog.Closed += (_, _) => tcs.TrySetResult(dialog.Result);
        dialog.ShowDialog();
        return await tcs.Task;
    }

    public static bool Show(Window? owner, string message, string title = "确认")
    {
        var dialog = new ConfirmDialog(message, title);
        if (owner != null && owner.IsVisible)
            dialog.Owner = owner;
        else if (Application.Current.MainWindow != null && Application.Current.MainWindow.IsVisible)
            dialog.Owner = Application.Current.MainWindow;
        dialog.ShowDialog();
        return dialog.Result;
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Button) return;
        DragMove();
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        Result = false;
        Close();
    }

    private void ConfirmButton_Click(object sender, RoutedEventArgs e)
    {
        Result = true;
        Close();
    }
}

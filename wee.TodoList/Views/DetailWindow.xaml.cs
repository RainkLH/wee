using System.Windows;
using System.Windows.Input;
using wee.TodoList.Services;

namespace wee.TodoList.Views;

public partial class DetailWindow : Window
{
    private static DetailWindow? _instance;
    private readonly TodoService _todoService;

    private DetailWindow(TodoService todoService)
    {
        InitializeComponent();
        _todoService = todoService;
        DataContext = new ViewModels.DetailViewModel(todoService);
        Closing += (s, e) => _instance = null;
        Loaded += (s, e) => CenterToScreen();
    }

    private void CenterToScreen()
    {
        var workArea = SystemParameters.WorkArea;
        Left = workArea.Left + (workArea.Width - Width) / 2;
        Top = workArea.Top + (workArea.Height - Height) / 2;
    }

    public static void ShowOrActivate(TodoService todoService)
    {
        if (_instance != null)
        {
            if (_instance.WindowState == WindowState.Minimized)
                _instance.WindowState = WindowState.Normal;
            _instance.Activate();
            return;
        }
        _instance = new DetailWindow(todoService);
        _instance.Show();
    }

    public static void RefreshIfOpen()
    {
        (_instance?.DataContext as ViewModels.DetailViewModel)?.Refresh();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        else
        {
            DragMove();
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        _instance = null;
        Close();
    }
}

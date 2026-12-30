using wee.Memo.Models;
using wee.Memo.Services;
using wee.Memo.ViewModels;

namespace wee.Memo.Views;

public partial class MainWindow : Window
{
    private static MainWindow? _instance;
    private readonly MainViewModel _viewModel;
    private readonly MemoService _memoService;

    public MainWindow(MemoService memoService)
    {
        InitializeComponent();

        _memoService = memoService;
        _viewModel = new MainViewModel(memoService);
        DataContext = _viewModel;

        _viewModel.MemoOpenRequested += OpenMemoWindow;
        _viewModel.NewMemoRequested += CreateAndOpenMemo;
        _viewModel.DeleteMemoRequested += DeleteMemoAsync;

        Loaded += async (_, _) => await _viewModel.LoadDataAsync();
    }

    public static void ShowOrActivate(MemoService memoService)
    {
        if (_instance != null)
        {
            if (_instance.WindowState == WindowState.Minimized)
                _instance.WindowState = WindowState.Normal;
            _instance.Show();
            _instance.Activate();
            return;
        }
        _instance = new MainWindow(memoService);
        _instance.Show();
    }

    public static async Task RefreshIfOpen()
    {
        if (_instance != null)
        {
            await _instance.Dispatcher.InvokeAsync(async () =>
            {
                await _instance._viewModel.LoadDataAsync();
            });
        }
    }

    private void Window_Closing(object sender, CancelEventArgs e)
    {
        // Hide instead of closing
        e.Cancel = true;
        Hide();
    }

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Button) return;
        DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        // Hide instead of closing (tray controls exit)
        Hide();
    }

    private void OpenMemoWindow(MemoItem item)
    {
        var window = new MemoWindow(item, _memoService);
        wee.Memo.App.RegisterMemoWindow?.Invoke(window);
        window.Closed += async (_, _) => await RefreshList();
        window.Show();
    }

    private async void CreateAndOpenMemo(MemoItem item)
    {
        await _memoService.InsertAsync(item);
        OpenMemoWindow(item);
        await RefreshList();
    }

    private async void DeleteMemoAsync(MemoItem item)
    {
        var confirmed = ConfirmDialog.Show(this, $"确认删除这条便笺？", "删除确认");
        if (!confirmed) return;

        // Close any open MemoWindow for this item
        wee.Memo.App.CloseMemoWindowForItem?.Invoke(item);

        await _viewModel.DeleteMemoAsync(item);
    }

    private void Item_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2 && sender is FrameworkElement fe && fe.DataContext is MemoItem item)
        {
            OpenMemoWindow(item);
        }
    }

    private void Item_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is MemoItem item)
        {
            fe.ContextMenu.DataContext = item;
            fe.ContextMenu.IsOpen = true;
            e.Handled = true;
        }
    }

    private void MenuOpen_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.DataContext is MemoItem item)
        {
            OpenMemoWindow(item);
        }
    }

    private void MenuDelete_Click(object sender, RoutedEventArgs e)
    {
        if (sender is MenuItem mi && mi.DataContext is MemoItem item)
        {
            DeleteMemoAsync(item);
        }
    }

    public async Task RefreshList()
    {
        await Dispatcher.InvokeAsync(async () =>
        {
            await _viewModel.LoadDataAsync();
        });
    }
}

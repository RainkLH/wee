using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using wee.TodoList.Services;
using wee.TodoList.Views;

namespace wee.TodoList.ViewModels;

public class IconViewModel : INotifyPropertyChanged
{
    private readonly TodoService _todoService;
    private readonly DesktopIconWindow _iconWindow;
    private int _todayIncomplete;
    private int _todayCompleted;

    public IconViewModel(TodoService todoService, DesktopIconWindow iconWindow)
    {
        _todoService = todoService;
        _iconWindow = iconWindow;

        // 监听 DetailWindow 数据刷新，自动更新图标数值
        DetailViewModel.DataRefreshed += async () => await RefreshAsync();

        OpenDetailCommand = new RelayCommand(_ => OpenOrActivateDetail());
        AddTaskCommand = new RelayCommand(async _ => await OpenAddTask());
    }

    public int TodayIncomplete
    {
        get => _todayIncomplete;
        set { _todayIncomplete = value; OnPropertyChanged(); }
    }

    public int TodayCompleted
    {
        get => _todayCompleted;
        set { _todayCompleted = value; OnPropertyChanged(); }
    }

    public string DisplayText => $"{TodayCompleted}/{TodayIncomplete}";

    public ICommand OpenDetailCommand { get; }
    public ICommand AddTaskCommand { get; }

    public async Task RefreshAsync()
    {
        TodayIncomplete = await _todoService.GetTodayIncompleteCountAsync();
        TodayCompleted = await _todoService.GetTodayCompletedCountAsync();
    }

    private void OpenOrActivateDetail()
    {
        DetailWindow.ShowOrActivate(_todoService);
    }

    private async Task OpenAddTask()
    {
        var editWin = new EditTodoWindow
        {
            DataContext = new EditTodoViewModel(_todoService)
        };
        editWin.ShowDialog();
        await RefreshAsync();
        DetailWindow.RefreshIfOpen();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class RelayCommand : ICommand
{
    private readonly Action<object?> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;
    public void Execute(object? parameter) => _execute(parameter);

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }
}

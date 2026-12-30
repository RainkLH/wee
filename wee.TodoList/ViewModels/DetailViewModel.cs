using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using wee.TodoList.Models;
using wee.TodoList.Services;

namespace wee.TodoList.ViewModels;

public class DetailViewModel : INotifyPropertyChanged
{
    public static event Action? DataRefreshed;

    private readonly TodoService _todoService;
    private string _activeTab;
    private ObservableCollection<TodoGroup> _groups = new();
    private int _pendingCount;

    public DetailViewModel(TodoService todoService)
    {
        _todoService = todoService;
        _activeTab = "待办";

        SwitchTabCommand = new RelayCommand(param => SwitchTab((string)param!));
        OpenAddWindowCommand = new RelayCommand(async _ => await OpenAddWindow());
        ToggleCompleteCommand = new RelayCommand(async param => await ToggleComplete((TodoItem)param!));
        DeleteCommand = new RelayCommand(async param => await Delete((TodoItem)param!));
        ToggleCollapseCommand = new RelayCommand(param => ToggleCollapse((TodoGroup)param!));
        EditCommand = new RelayCommand(async param => await Edit((TodoItem)param!));

        _ = LoadDataAsync();
    }

    public string ActiveTab
    {
        get => _activeTab;
        set { _activeTab = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsPendingTab)); OnPropertyChanged(nameof(ShowAddButton)); }
    }

    public bool IsPendingTab => ActiveTab == "待办";
    public bool ShowAddButton => IsPendingTab;
    public string PendingSummary => IsPendingTab ? $"共 {PendingCount} 项待办" : "";

    public int PendingCount
    {
        get => _pendingCount;
        set { _pendingCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(PendingSummary)); }
    }

    public ObservableCollection<TodoGroup> Groups
    {
        get => _groups;
        set { _groups = value; OnPropertyChanged(); }
    }

    public ICommand SwitchTabCommand { get; }
    public ICommand OpenAddWindowCommand { get; }
    public ICommand ToggleCompleteCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand ToggleCollapseCommand { get; }
    public ICommand EditCommand { get; }

    public async Task LoadDataAsync()
    {
        List<TodoItem> items;
        if (IsPendingTab)
            items = await _todoService.GetIncompleteItemsAsync();
        else
            items = await _todoService.GetHistoryItemsAsync();

        Groups = BuildGroups(items);
        PendingCount = items.Count;
        DataRefreshed?.Invoke();
    }

    public void Refresh()
    {
        _ = LoadDataAsync();
    }

    private ObservableCollection<TodoGroup> BuildGroups(List<TodoItem> items)
    {
        var groups = items
            .GroupBy(t => t.TargetDate.Date)
            .OrderBy(g => g.Key)
            .Select(g =>
            {
                var sorted = IsPendingTab
                    ? g.OrderBy(t => t.IsCompleted).ThenByDescending(t => t.CreatedAt)
                    : g.OrderByDescending(t => t.CompletedAt ?? DateTime.MinValue);

                return new TodoGroup
                {
                    Date = g.Key,
                    Items = new ObservableCollection<TodoItem>(sorted)
                };
            });

        return new ObservableCollection<TodoGroup>(groups);
    }

    private void SwitchTab(string tab)
    {
        if (ActiveTab == tab) return;
        ActiveTab = tab;
        _ = LoadDataAsync();
    }

    private async Task OpenAddWindow()
    {
        var editVm = new EditTodoViewModel(_todoService);
        var editWin = new Views.EditTodoWindow { DataContext = editVm };
        editWin.ShowDialog();
        await LoadDataAsync();
    }

    private async Task ToggleComplete(TodoItem item)
    {
        await _todoService.ToggleCompleteAsync(item);
        await LoadDataAsync();
    }

    private async Task Delete(TodoItem item)
    {
        var result = MessageBox.Show(
            $"确定删除「{item.Title}」吗？",
            "确认删除", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result == MessageBoxResult.Yes)
        {
            await _todoService.DeleteAsync(item);
            await LoadDataAsync();
        }
    }

    private void ToggleCollapse(TodoGroup group)
    {
        group.IsCollapsed = !group.IsCollapsed;
    }

    private async Task Edit(TodoItem item)
    {
        var editVm = new EditTodoViewModel(_todoService, item);
        var editWin = new Views.EditTodoWindow { DataContext = editVm };
        editWin.ShowDialog();
        await LoadDataAsync();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public class TodoGroup : INotifyPropertyChanged
{
    private bool _isCollapsed;

    public DateTime Date { get; set; }
    public string DateLabel => Date.ToString("yyyy-MM-dd");

    public bool IsCollapsed
    {
        get => _isCollapsed;
        set { _isCollapsed = value; OnPropertyChanged(); OnPropertyChanged(nameof(ExpandIcon)); }
    }

    public string ExpandIcon => IsCollapsed ? "👊" : "🖐";//"▶" : "▼";//"👉":"👇"

    public ObservableCollection<TodoItem> Items { get; set; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

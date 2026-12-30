using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using wee.TodoList.Models;
using wee.TodoList.Services;

namespace wee.TodoList.ViewModels;

public class EditTodoViewModel : INotifyPropertyChanged
{
    private readonly TodoService _todoService;
    private readonly TodoItem? _original;
    private string _title;
    private PriorityLevel _priority;
    private DateTime _targetDate;
    private string? _description;

    public EditTodoViewModel(TodoService todoService, TodoItem? source = null)
    {
        _todoService = todoService;
        _original = source;

        _title = source?.Title ?? "";
        _priority = source?.Priority ?? PriorityLevel.None;
        _targetDate = source?.TargetDate ?? DateTime.Today.AddDays(1);
        _description = source?.Description;

        SaveCommand = new RelayCommand(async _ => await Save());
        CancelCommand = new RelayCommand(_ => Cancel());
    }

    public bool IsNew => _original == null;

    public string WindowTitle => IsNew ? "新增任务" : "任务详情";

    public string Title
    {
        get => _title;
        set { _title = value; OnPropertyChanged(); }
    }

    public PriorityLevel Priority
    {
        get => _priority;
        set { _priority = value; OnPropertyChanged(); OnPropertyChanged(nameof(PriorityLabel)); }
    }

    public DateTime TargetDate
    {
        get => _targetDate;
        set { _targetDate = value; OnPropertyChanged(); }
    }

    public string? Description
    {
        get => _description;
        set { _description = value; OnPropertyChanged(); }
    }

    public string PriorityLabel => Priority switch
    {
        PriorityLevel.High => "高",
        PriorityLevel.Medium => "中",
        PriorityLevel.Low => "低",
        _ => "无"
    };

    public ICommand SaveCommand { get; }
    public ICommand CancelCommand { get; }

    private async Task Save()
    {
        if (string.IsNullOrWhiteSpace(Title))
        {
            MessageBox.Show("标题不能为空", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (_original != null)
        {
            _original.Title = Title;
            _original.Priority = Priority;
            _original.TargetDate = TargetDate;
            _original.Description = Description;
            await _todoService.UpdateAsync(_original);
        }
        else
        {
            await _todoService.InsertAsync(new TodoItem
            {
                Title = Title,
                Priority = Priority,
                TargetDate = TargetDate.Date,
                Description = Description,
                CreatedAt = DateTime.Now
            });
        }
        CloseWindow(true);
    }

    private void Cancel()
    {
        CloseWindow(false);
    }

    private void CloseWindow(bool? dialogResult)
    {
        foreach (Window win in Application.Current.Windows)
        {
            if (win is Views.EditTodoWindow editWin && editWin.DataContext == this)
            {
                editWin.DialogResult = dialogResult;
                editWin.Close();
                break;
            }
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

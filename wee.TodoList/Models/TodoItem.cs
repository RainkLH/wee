using System.ComponentModel;
using System.Runtime.CompilerServices;
using SQLite;

namespace wee.TodoList.Models;

[Table("TodoItems")]
public class TodoItem : INotifyPropertyChanged
{
    private int _id;
    private string _title = "";
    private string? _description;
    private PriorityLevel _priority;
    private string? _tag;
    private bool _isCompleted;
    private DateTime? _completedAt;
    private DateTime _createdAt = DateTime.Now;
    private DateTime _targetDate = DateTime.Today;

    [PrimaryKey, AutoIncrement]
    public int Id
    {
        get => _id;
        set { _id = value; OnPropertyChanged(); }
    }

    [MaxLength(200), NotNull]
    public string Title
    {
        get => _title;
        set { _title = value; OnPropertyChanged(); }
    }

    [MaxLength(1000)]
    public string? Description
    {
        get => _description;
        set { _description = value; OnPropertyChanged(); }
    }

    public PriorityLevel Priority
    {
        get => _priority;
        set { _priority = value; OnPropertyChanged(); OnPropertyChanged(nameof(PriorityLabel)); }
    }

    [MaxLength(50)]
    public string? Tag
    {
        get => _tag;
        set { _tag = value; OnPropertyChanged(); }
    }

    public bool IsCompleted
    {
        get => _isCompleted;
        set { _isCompleted = value; OnPropertyChanged(); }
    }

    public DateTime? CompletedAt
    {
        get => _completedAt;
        set { _completedAt = value; OnPropertyChanged(); }
    }

    public DateTime CreatedAt
    {
        get => _createdAt;
        set { _createdAt = value; OnPropertyChanged(); }
    }

    public DateTime TargetDate
    {
        get => _targetDate;
        set { _targetDate = value; OnPropertyChanged(); }
    }

    [Ignore]
    public string PriorityLabel => Priority switch
    {
        PriorityLevel.High => "高",
        PriorityLevel.Medium => "中",
        PriorityLevel.Low => "低",
        _ => "无"
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

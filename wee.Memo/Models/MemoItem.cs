using SQLite;

namespace wee.Memo.Models;

[Table("MemoItems")]
public class MemoItem : INotifyPropertyChanged
{
    [PrimaryKey, AutoIncrement]
    public int Id { get; set; }

    public string ContentXaml { get; set; } = "";

    [MaxLength(200)]
    public string PlainText { get; set; } = "";

    [MaxLength(20)]
    public string ColorName { get; set; } = "Gray";

    public bool IsPinned { get; set; }

    public double WindowLeft { get; set; }
    public double WindowTop { get; set; }
    public double WindowWidth { get; set; } = 320;
    public double WindowHeight { get; set; } = 380;

    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime ModifiedAt { get; set; } = DateTime.Now;

    [Ignore]
    public string PreviewText => string.IsNullOrWhiteSpace(PlainText)
        ? "(空便笺)"
        : PlainText.Length > 60
            ? PlainText[..60] + "..."
            : PlainText;

    [Ignore]
    public string TimeLabel => ModifiedAt.ToString("HH:mm");

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

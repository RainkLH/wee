using wee.Memo.Models;
using wee.Memo.Services;

namespace wee.Memo.ViewModels;

public class MemoViewModel : INotifyPropertyChanged
{
    private readonly MemoService _service;
    private readonly Action<MemoItem>? _onNewMemoRequested;

    public MemoItem Item { get; }

    public MemoViewModel(MemoItem item, MemoService service, Action<MemoItem>? onNewMemoRequested = null)
    {
        Item = item;
        _service = service;
        _onNewMemoRequested = onNewMemoRequested;

        NewMemoCommand = new RelayCommand(NewMemo);
        TogglePinCommand = new RelayCommand(TogglePin);
        DeleteMemoCommand = new RelayCommand(DeleteMemo);
        ShowListCommand = new RelayCommand(ShowList);
        InsertImageCommand = new RelayCommand(InsertImage);
        ChangeColorCommand = new RelayCommand<string>(ChangeColor);
    }

    public string ColorName
    {
        get => Item.ColorName;
        set
        {
            if (Item.ColorName != value)
            {
                Item.ColorName = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(ColorBarBrush));
                OnPropertyChanged(nameof(AccentBrush));
                _ = AutoSaveWithoutDocAsync();
            }
        }
    }

    public bool IsPinned
    {
        get => Item.IsPinned;
        set
        {
            if (Item.IsPinned != value)
            {
                Item.IsPinned = value;
                OnPropertyChanged();
                OnPinnedChanged?.Invoke(value);
                _ = AutoSaveWithoutDocAsync();
            }
        }
    }

    public double WindowWidth { get => Item.WindowWidth; set => Item.WindowWidth = value; }
    public double WindowHeight { get => Item.WindowHeight; set => Item.WindowHeight = value; }

    public SolidColorBrush ColorBarBrush => MemoColors.GetBarBrush(ColorName);
    public SolidColorBrush AccentBrush => MemoColors.GetAccentBrush(ColorName);

    // Format states for toggle button bindings
    private bool _isBold;
    public bool IsBold { get => _isBold; set { _isBold = value; OnPropertyChanged(); } }

    private bool _isItalic;
    public bool IsItalic { get => _isItalic; set { _isItalic = value; OnPropertyChanged(); } }

    private bool _isUnderline;
    public bool IsUnderline { get => _isUnderline; set { _isUnderline = value; OnPropertyChanged(); } }

    private bool _isBullet;
    public bool IsBullet { get => _isBullet; set { _isBullet = value; OnPropertyChanged(); } }

    private bool _isNumbered;
    public bool IsNumbered { get => _isNumbered; set { _isNumbered = value; OnPropertyChanged(); } }

    public Action<bool>? OnPinnedChanged;

    // Commands
    public ICommand NewMemoCommand { get; }
    public ICommand TogglePinCommand { get; }
    public ICommand DeleteMemoCommand { get; }
    public ICommand ShowListCommand { get; }
    public ICommand InsertImageCommand { get; }
    public ICommand ChangeColorCommand { get; }

    public event Action? ShowListRequested;
    public event Action? DeleteRequested;

    private void NewMemo()
    {
        var newItem = new MemoItem { ColorName = Item.ColorName };
        _onNewMemoRequested?.Invoke(newItem);
    }

    private void TogglePin()
    {
        IsPinned = !IsPinned;
    }

    private void DeleteMemo()
    {
        DeleteRequested?.Invoke();
    }

    private void ShowList()
    {
        ShowListRequested?.Invoke();
    }

    private void InsertImage()
    {
        // Handled in MemoWindow code-behind for RichTextBox access
    }

    private void ChangeColor(string? colorName)
    {
        if (!string.IsNullOrEmpty(colorName))
            ColorName = colorName;
    }

    public async Task AutoSaveAsync(FlowDocument document)
    {
        using var stream = new MemoryStream();
        XamlWriter.Save(document, stream);
        stream.Position = 0;
        using var reader = new StreamReader(stream);
        Item.ContentXaml = reader.ReadToEnd();

        var textRange = new TextRange(document.ContentStart, document.ContentEnd);
        var text = textRange.Text;
        Item.PlainText = text.Length > 200 ? text[..200] : text;
        Item.ModifiedAt = DateTime.Now;

        await _service.UpdateAsync(Item);
    }

    public async Task AutoSaveWithoutDocAsync()
    {
        Item.ModifiedAt = DateTime.Now;
        await _service.UpdateAsync(Item);
    }

    public async Task SaveWindowPositionAsync(double left, double top, double width, double height)
    {
        Item.WindowLeft = left;
        Item.WindowTop = top;
        Item.WindowWidth = width;
        Item.WindowHeight = height;
        Item.ModifiedAt = DateTime.Now;
        await _service.UpdateAsync(Item);
    }

    public FlowDocument LoadDocument()
    {
        if (string.IsNullOrEmpty(Item.ContentXaml))
            return new FlowDocument();

        try
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(Item.ContentXaml));
            return (FlowDocument)XamlReader.Load(stream);
        }
        catch
        {
            return new FlowDocument();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

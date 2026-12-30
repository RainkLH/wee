using System.Windows.Input;
using wee.Memo.Models;
using wee.Memo.Services;

namespace wee.Memo.ViewModels;

public class MainViewModel : INotifyPropertyChanged
{
    private readonly MemoService _memoService;
    private CancellationTokenSource? _searchCts;

    public MainViewModel(MemoService memoService)
    {
        _memoService = memoService;
        NewMemoCommand = new RelayCommand(NewMemo);
        OpenMemoCommand = new RelayCommand<MemoItem>(OpenMemo);
    }

    public ObservableCollection<MemoItem> Items { get; } = new();

    private string _searchText = "";
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (_searchText != value)
            {
                _searchText = value;
                OnPropertyChanged();
                DebounceSearch();
            }
        }
    }

    public ICommand NewMemoCommand { get; }
    public ICommand OpenMemoCommand { get; }

    public event Action<MemoItem>? MemoOpenRequested;
    public event Action<MemoItem>? NewMemoRequested;
    public event Action<MemoItem>? DeleteMemoRequested;

    public async Task LoadDataAsync()
    {
        var items = await _memoService.GetAllAsync();
        Items.Clear();
        foreach (var item in items)
            Items.Add(item);
    }

    public async Task DeleteMemoAsync(MemoItem item)
    {
        await _memoService.DeleteAsync(item);
        Items.Remove(item);
    }

    private async void DebounceSearch()
    {
        _searchCts?.Cancel();
        _searchCts = new CancellationTokenSource();
        var token = _searchCts.Token;
        try
        {
            await Task.Delay(300, token);
            var items = string.IsNullOrWhiteSpace(_searchText)
                ? await _memoService.GetAllAsync()
                : await _memoService.SearchAsync(_searchText);
            Items.Clear();
            foreach (var item in items)
                Items.Add(item);
        }
        catch (TaskCanceledException) { }
    }

    private void NewMemo()
    {
        var item = new MemoItem { ColorName = "Gray" };
        NewMemoRequested?.Invoke(item);
    }

    private void OpenMemo(MemoItem? item)
    {
        if (item != null)
            MemoOpenRequested?.Invoke(item);
    }

    public void RequestDelete(MemoItem item) => DeleteMemoRequested?.Invoke(item);

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}

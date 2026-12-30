using System.Windows.Data;
using wee.Memo.Models;
using wee.Memo.Services;
using wee.Memo.ViewModels;

namespace wee.Memo.Views;

public partial class MemoWindow : Window
{
    private readonly MemoViewModel _viewModel;
    private readonly MemoService _memoService;
    private DispatcherTimer? _savePositionTimer;
    private DispatcherTimer? _autoSaveTimer;
    private bool _isClosing;
    private bool _isLoadingDoc;

    public MemoItem MemoItem => _viewModel.Item;

    public MemoWindow(MemoItem item, MemoService memoService, Action<MemoItem>? onNewMemoRequested = null)
    {
        InitializeComponent();

        _memoService = memoService;
        _viewModel = new MemoViewModel(item, memoService, onNewMemoRequested ?? OnNewMemoDefault);
        DataContext = _viewModel;

        _viewModel.OnPinnedChanged += OnPinnedChanged;
        _viewModel.ShowListRequested += OnShowList;
        _viewModel.DeleteRequested += OnDeleteRequested;

        Title = $"便笺 - {item.Id}";

        // New memo (no saved position) → center on screen; existing memo → restore last position
        if (item.Id == 0 || (item.WindowLeft == 0 && item.WindowTop == 0))
        {
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        else
        {
            if (item.WindowWidth > 0) Width = item.WindowWidth;
            if (item.WindowHeight > 0) Height = item.WindowHeight;
            if (item.WindowLeft >= -200 && item.WindowLeft <= SystemParameters.VirtualScreenWidth + 200)
                Left = item.WindowLeft;
            else
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
            if (item.WindowTop >= -200 && item.WindowTop <= SystemParameters.VirtualScreenHeight + 200)
                Top = item.WindowTop;
        }

        _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        _autoSaveTimer.Tick += async (_, _) =>
        {
            _autoSaveTimer.Stop();
            if (!_isClosing && !_isLoadingDoc)
            {
                await _viewModel.AutoSaveAsync(Editor.Document);
                await MainWindow.RefreshIfOpen();
            }
        };
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        _isLoadingDoc = true;
        var doc = _viewModel.LoadDocument();
        Editor.Document = doc;
        _isLoadingDoc = false;

        // Apply pinned state if loaded from a pinned memo
        ApplyPinState(_viewModel.IsPinned);

        CommandManager.AddPreviewExecutedHandler(Editor, OnEditorCommandExecuted);
        CommandManager.AddPreviewExecutedHandler(Editor, OnPasteCommand);
    }

    private void OnPasteCommand(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.Command != ApplicationCommands.Paste) return;

        // Image paste → embed as image (original behavior)
        if (Clipboard.ContainsImage())
        {
            e.Handled = true;
            var bitmapSource = Clipboard.GetImage();
            if (bitmapSource != null)
            {
                try
                {
                    var encoder = new PngBitmapEncoder();
                    encoder.Frames.Add(BitmapFrame.Create(bitmapSource));
                    using var ms = new MemoryStream();
                    encoder.Save(ms);
                    ms.Position = 0;

                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.StreamSource = ms;
                    bmp.EndInit();
                    bmp.Freeze();

                    var img = new Image
                    {
                        Source = bmp,
                        MaxWidth = Math.Max(80, Editor.ActualWidth - 30),
                        Stretch = Stretch.Uniform
                    };

                    var container = new InlineUIContainer(img, Editor.CaretPosition);
                    Editor.CaretPosition = container.ElementEnd;
                    Editor.Focus();
                }
                catch
                {
                    // Image paste failed silently — fall back to default paste if possible
                }
            }
            return;
        }

        // Text paste → plain text only (strip formatting)
        if (Clipboard.ContainsText())
        {
            e.Handled = true;
            var text = Clipboard.GetText(System.Windows.TextDataFormat.UnicodeText) ?? Clipboard.GetText();
            if (!string.IsNullOrEmpty(text))
            {
                Editor.BeginChange();
                try
                {
                    // Insert text at caret, replacing any selection
                    if (Editor.Selection != null && !Editor.Selection.IsEmpty)
                    {
                        Editor.Selection.Text = "";
                    }
                    Editor.CaretPosition.InsertTextInRun(text);
                    // Move caret to end of inserted text
                    var newCaret = Editor.CaretPosition.GetPositionAtOffset(text.Length);
                    if (newCaret != null)
                    {
                        Editor.CaretPosition = newCaret;
                    }
                    Editor.Focus();
                }
                finally
                {
                    Editor.EndChange();
                }
            }
        }
    }

    private void OnEditorCommandExecuted(object sender, ExecutedRoutedEventArgs e)
    {
        if (e.Command == EditingCommands.ToggleBold)
            _viewModel.IsBold = !_viewModel.IsBold;
        else if (e.Command == EditingCommands.ToggleItalic)
            _viewModel.IsItalic = !_viewModel.IsItalic;
        else if (e.Command == EditingCommands.ToggleUnderline)
            _viewModel.IsUnderline = !_viewModel.IsUnderline;
        else if (e.Command == EditingCommands.ToggleBullets)
            _viewModel.IsBullet = !_viewModel.IsBullet;
        else if (e.Command == EditingCommands.ToggleNumbering)
            _viewModel.IsNumbered = !_viewModel.IsNumbered;
    }

    // ===== Format buttons =====
    private void FormatBold_Click(object sender, RoutedEventArgs e) => EditingCommands.ToggleBold.Execute(null, Editor);
    private void FormatItalic_Click(object sender, RoutedEventArgs e) => EditingCommands.ToggleItalic.Execute(null, Editor);
    private void FormatUnderline_Click(object sender, RoutedEventArgs e) => EditingCommands.ToggleUnderline.Execute(null, Editor);
    private void FormatBullet_Click(object sender, RoutedEventArgs e) => EditingCommands.ToggleBullets.Execute(null, Editor);
    private void FormatNumbered_Click(object sender, RoutedEventArgs e) => EditingCommands.ToggleNumbering.Execute(null, Editor);

    private void InsertImageButton_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Filter = "图片|*.png;*.jpg;*.jpeg;*.bmp;*.gif",
            Title = "选择要插入的图片"
        };
        if (dlg.ShowDialog() == true)
        {
            InsertImageAtCaret(dlg.FileName);
        }
    }

    private void InsertImageAtCaret(string filePath)
    {
        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(filePath);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            bitmap.Freeze();

            var img = new Image
            {
                Source = bitmap,
                MaxWidth = Editor.ActualWidth - 30,
                Stretch = Stretch.Uniform
            };

            var container = new InlineUIContainer(img, Editor.CaretPosition);
            Editor.CaretPosition = container.ElementEnd;
            Editor.Focus();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"插入图片失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ===== Drag & Drop images =====
    private void Editor_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Bitmap))
            e.Effects = DragDropEffects.Copy;
        else
            e.Effects = DragDropEffects.None;
        e.Handled = true;
    }

    private void Editor_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            foreach (var file in files)
            {
                var ext = Path.GetExtension(file).ToLower();
                if (ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif")
                {
                    InsertImageAtCaret(file);
                }
            }
        }
        else if (e.Data.GetDataPresent(DataFormats.Bitmap))
        {
            var bmp = e.Data.GetData(DataFormats.Bitmap) as System.Drawing.Bitmap;
            if (bmp != null)
            {
                var tempPath = Path.GetTempFileName() + ".png";
                bmp.Save(tempPath, System.Drawing.Imaging.ImageFormat.Png);
                InsertImageAtCaret(tempPath);
            }
        }
        e.Handled = true;
    }

    // ===== Title bar buttons =====
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource is Button or ToggleButton)
            return;
        DragMove();
    }

    private void AddButton_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.NewMemoCommand.Execute(null);
    }

    private void OnNewMemoDefault(MemoItem newItem)
    {
        Dispatcher.InvokeAsync(async () =>
        {
            await _memoService.InsertAsync(newItem);
            var window = new MemoWindow(newItem, _memoService);
            wee.Memo.App.RegisterMemoWindow?.Invoke(window);
            window.Show();
        });
    }

    private void MoreButton_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu();

        // Color selection submenu
        var colorMenu = new MenuItem { Header = "背景颜色" };
        var colorPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
        foreach (var kvp in MemoColors.BuiltIn)
        {
            var colorKey = kvp.Key;
            var info = kvp.Value;
            var colorBlock = new System.Windows.Shapes.Rectangle
            {
                Width = 20, Height = 20,
                Fill = new SolidColorBrush((Color)ColorConverter.ConvertFromString(info.AccentColor)),
                Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString(info.BarBackground)),
                StrokeThickness = 1,
                Margin = new Thickness(2),
                Cursor = System.Windows.Input.Cursors.Hand,
                RadiusX = 2, RadiusY = 2
            };
            colorBlock.MouseLeftButtonDown += (s, args) =>
            {
                _viewModel.ChangeColorCommand.Execute(colorKey);
                args.Handled = true;
                menu.IsOpen = false;
            };
            colorPanel.Children.Add(colorBlock);
        }
        var colorSubMenu = new MenuItem { StaysOpenOnClick = true };
        colorSubMenu.Header = colorPanel;
        colorMenu.Items.Add(colorSubMenu);
        menu.Items.Add(colorMenu);

        menu.Items.Add(new Separator());
        var showList = new MenuItem { Header = "查看列表" };
        showList.Click += (_, _) => _viewModel.ShowListCommand.Execute(null);
        menu.Items.Add(showList);

        menu.Items.Add(new Separator());
        var deleteMemo = new MenuItem { Header = "删除便笺", Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF6B6B")) };
        deleteMemo.Click += (_, _) => _viewModel.DeleteMemoCommand.Execute(null);
        menu.Items.Add(deleteMemo);

        // Anchor the menu to the ⋯ button so it appears under it
        menu.PlacementTarget = MoreButton;
        menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
        menu.IsOpen = true;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void PinButton_Click(object sender, RoutedEventArgs e)
    {
        // IsChecked is two-way bound to IsPinned; just apply the new state.
        ApplyPinState(_viewModel.IsPinned);
    }

    private void OnPinnedChanged(bool isPinned)
    {
        ApplyPinState(isPinned);
    }

    private void ApplyPinState(bool isPinned)
    {
        Topmost = isPinned;
    }

    private void Window_StateChanged(object? sender, EventArgs e)
    {
        // Restore Topmost when restored from minimized (only if pinned)
        if (WindowState != WindowState.Minimized)
        {
            Topmost = _viewModel.IsPinned;
        }
    }

    // ===== Auto-save =====
    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingDoc) return;
        _autoSaveTimer?.Stop();
        _autoSaveTimer?.Start();
    }

    private async void Editor_LostFocus(object sender, RoutedEventArgs e)
    {
        if (_isClosing) return;
        _autoSaveTimer?.Stop();
        await _viewModel.AutoSaveAsync(Editor.Document);
        await MainWindow.RefreshIfOpen();
    }

    private void Editor_SelectionChanged(object sender, RoutedEventArgs e)
    {
        var selection = Editor.Selection;
        _viewModel.IsBold = selection.GetPropertyValue(TextElement.FontWeightProperty) is FontWeight fw && fw == FontWeights.Bold;
        _viewModel.IsItalic = selection.GetPropertyValue(TextElement.FontStyleProperty) is FontStyle fs && fs == FontStyles.Italic;
        _viewModel.IsUnderline = selection.GetPropertyValue(Inline.TextDecorationsProperty) is TextDecorationCollection tdc && tdc.Count > 0;
    }

    // ===== Window position save =====
    private void Window_LocationChanged(object? sender, EventArgs e)
    {
        if (_isClosing || WindowState == WindowState.Minimized) return;
        DebounceSavePosition();
    }

    private void Window_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_isClosing || WindowState == WindowState.Minimized) return;
        _viewModel.WindowWidth = Width;
        _viewModel.WindowHeight = Height;
        DebounceSavePosition();
    }

    private void DebounceSavePosition()
    {
        if (_savePositionTimer == null)
        {
            _savePositionTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _savePositionTimer.Tick += async (_, _) =>
            {
                _savePositionTimer.Stop();
                if (!_isClosing)
                {
                    await _viewModel.SaveWindowPositionAsync(Left, Top, Width, Height);
                }
            };
        }
        _savePositionTimer.Stop();
        _savePositionTimer.Start();
    }

    // ===== Window close =====
    private async void Window_Closing(object sender, CancelEventArgs e)
    {
        _isClosing = true;
        _savePositionTimer?.Stop();
        _autoSaveTimer?.Stop();
        await _viewModel.AutoSaveAsync(Editor.Document);
        await _viewModel.SaveWindowPositionAsync(Left, Top, Width, Height);
        await MainWindow.RefreshIfOpen();
    }

    private void OnShowList()
    {
        MainWindow.ShowOrActivate(_memoService);
    }

    private async void OnDeleteRequested()
    {
        var confirmed = ConfirmDialog.Show(this, "确认删除这条便笺？", "删除确认");
        if (!confirmed) return;
        await _memoService.DeleteAsync(_viewModel.Item);
        Close();
    }
}

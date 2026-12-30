using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using wee.Ocr.Imaging;
using wee.Ocr.ViewModels;

namespace wee.Ocr;

public partial class MainWindow : Window
{
    private MainViewModel _vm = null!;
    private Settings.AppSettings _settings = null!;

    // 图片缩放/平移视图状态
    private double _scale = 1;
    private bool _isFit = true;
    private bool _panning;
    private Point _panStart;
    private double _panOriginX, _panOriginY;

    public MainWindow()
    {
        InitializeComponent();
        _settings = Settings.AppSettings.Load();
        ApplyWindowGeometry();
        ApplyPaneFraction();
    }

    private void ApplyWindowGeometry()
    {
        Width = _settings.Width;
        Height = _settings.Height;
        if (!double.IsNaN(_settings.Left) && !double.IsNaN(_settings.Top))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = _settings.Left;
            Top = _settings.Top;
        }
    }

    private void ApplyPaneFraction()
    {
        LeftColumn.Width = new GridLength(_settings.LeftPaneFraction, GridUnitType.Star);
        RightColumn.Width = new GridLength(1 - _settings.LeftPaneFraction, GridUnitType.Star);
    }

    private void SaveSettings()
    {
        _settings.Width = Width;
        _settings.Height = Height;
        _settings.Left = Left;
        _settings.Top = Top;
        double total = LeftColumn.ActualWidth + RightColumn.ActualWidth;
        if (total > 0) _settings.LeftPaneFraction = LeftColumn.ActualWidth / total;
        _settings.Save();
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_vm is not null) return;   // Loaded 可能多次触发，防止重建 VM 重置界面
        _vm = new MainViewModel(_settings);
        DataContext = _vm;
        _vm.PropertyChanged += Vm_PropertyChanged;

        // FR-01：启动读一次剪贴板（静默），图片先显示，引擎就绪后自动识别
        _vm.ImportFromClipboard(silent: true);
        await _vm.InitializeAsync();
    }

    private void Window_Closed(object? sender, EventArgs e)
    {
        SaveSettings();
        _vm?.Dispose();
    }

    // 第二实例经命名管道通知：重读一次剪贴板并导入，把已有窗口激活到前台
    public void HandleSecondInstance()
    {
        _vm?.ImportFromClipboard(silent: true);
        if (WindowState == WindowState.Minimized)
            WindowState = WindowState.Normal;
        Activate();
        Focus();
    }

    private void Vm_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        switch (e.PropertyName)
        {
            case nameof(MainViewModel.Preview):
                bool has = _vm.HasImage;
                PreviewImage.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
                EmptyHint.Visibility = has ? Visibility.Collapsed : Visibility.Visible;
                ZoomBar.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
                if (has) FitImage();
                break;
        }
    }

    private void PinButton_Checked(object sender, RoutedEventArgs e) => Topmost = true;
    private void PinButton_Unchecked(object sender, RoutedEventArgs e) => Topmost = false;

    // ===== 图片缩放 / 平移 =====
    private void FitImage()
    {
        // _vm 在 Window_Loaded 才赋值，而 Show() 布局会先触发 SizeChanged，须 null 守卫
        if (_vm?.Preview is not BitmapSource src) return;
        double hostW = ImageHost.ActualWidth, hostH = ImageHost.ActualHeight;
        if (hostW <= 0 || hostH <= 0) return;

        double scale = Math.Min(hostW / src.PixelWidth, hostH / src.PixelHeight);   // 等比自适应填充，允许放大
        _scale = scale;
        ImageScale.ScaleX = ImageScale.ScaleY = scale;
        ImageTranslate.X = (hostW - src.PixelWidth * scale) / 2;
        ImageTranslate.Y = (hostH - src.PixelHeight * scale) / 2;
        _isFit = true;
    }

    // 以预览区中心为锚点缩放（底部 +/− 按钮）
    private void SetScaleCentered(double newScale)
    {
        if (_vm?.Preview is not BitmapSource) return;
        double hostW = ImageHost.ActualWidth, hostH = ImageHost.ActualHeight;
        if (hostW <= 0 || hostH <= 0) return;
        newScale = Math.Clamp(newScale, 0.05, 16);
        double cx = hostW / 2, cy = hostH / 2;
        double imgX = (cx - ImageTranslate.X) / _scale;
        double imgY = (cy - ImageTranslate.Y) / _scale;
        _scale = newScale;
        ImageScale.ScaleX = ImageScale.ScaleY = newScale;
        ImageTranslate.X = cx - imgX * newScale;
        ImageTranslate.Y = cy - imgY * newScale;
        _isFit = false;
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e) => SetScaleCentered(_scale * 1.25);
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => SetScaleCentered(_scale / 1.25);
    private void Fit_Click(object sender, RoutedEventArgs e) => FitImage();

    // 原始大小（1:1）居中
    private void Original_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.Preview is not BitmapSource src) return;
        double hostW = ImageHost.ActualWidth, hostH = ImageHost.ActualHeight;
        _scale = 1;
        ImageScale.ScaleX = ImageScale.ScaleY = 1;
        ImageTranslate.X = (hostW - src.PixelWidth) / 2;
        ImageTranslate.Y = (hostH - src.PixelHeight) / 2;
        _isFit = false;
    }

    private void ImageHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (_isFit) FitImage();
    }

    private void ImageHost_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (!_vm.HasImage) return;
        double factor = e.Delta > 0 ? 1.15 : 1 / 1.15;
        double newScale = Math.Clamp(_scale * factor, 0.05, 16);
        Point anchor = e.GetPosition(ImageHost);
        // 以光标为锚点：保持光标下的图像点不动
        double imgX = (anchor.X - ImageTranslate.X) / _scale;
        double imgY = (anchor.Y - ImageTranslate.Y) / _scale;
        _scale = newScale;
        ImageScale.ScaleX = ImageScale.ScaleY = newScale;
        ImageTranslate.X = anchor.X - imgX * newScale;
        ImageTranslate.Y = anchor.Y - imgY * newScale;
        _isFit = false;
        e.Handled = true;
    }

    private void ImageHost_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (!_vm.HasImage) return;
        _panning = true;
        _panStart = e.GetPosition(ImageHost);
        _panOriginX = ImageTranslate.X;
        _panOriginY = ImageTranslate.Y;
        ImageHost.CaptureMouse();
        e.Handled = true;
    }

    private void ImageHost_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_panning) return;
        Point p = e.GetPosition(ImageHost);
        ImageTranslate.X = _panOriginX + (p.X - _panStart.X);
        ImageTranslate.Y = _panOriginY + (p.Y - _panStart.Y);
        _isFit = false;
    }

    private void ImageHost_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_panning) return;
        _panning = false;
        ImageHost.ReleaseMouseCapture();
    }

    // ===== 拖放 =====
    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
        {
            var supported = files.Where(ImageLoader.IsSupported).ToArray();
            if (supported.Length == 0)
                _vm.ImportFromFile(files[0]);   // 触发"不支持的格式"提示
            else
            {
                _vm.ImportFromFile(supported[0]);   // 多文件取第一个受支持的图片
                if (files.Length > 1) _vm.ShowNote("已忽略其余文件");
            }
        }
        e.Handled = true;
    }

    // ===== 快捷键（PreviewKeyDown，焦点不在文本框时也生效） =====
    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Close();
            e.Handled = true;
            return;
        }

        var mod = Keyboard.Modifiers;
        if (mod == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.C)
        {
            _ = _vm.CopyTextAsync();
            e.Handled = true;
            return;
        }
        if (mod == ModifierKeys.Control)
        {
            switch (e.Key)
            {
                case Key.O: OpenDialog(); e.Handled = true; break;
                case Key.V: _vm.ImportFromClipboard(silent: false); e.Handled = true; break;
                case Key.R: _ = _vm.ReRecognizeAsync(); e.Handled = true; break;
                case Key.D0: FitImage(); e.Handled = true; break;
            }
        }
        // Ctrl+C 保留给文本框局部选中复制，不做全局劫持
    }

    private void OpenDialog()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = "打开图片",
            Filter = "图片文件|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp|所有文件|*.*"
        };
        if (dlg.ShowDialog(this) == true)
            _vm.ImportFromFile(dlg.FileName);
    }

    // ===== 标题栏 / 按钮 =====
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e) => Close();

    private void OpenImage_Click(object sender, RoutedEventArgs e) => OpenDialog();

    private void ReRecognize_Click(object sender, RoutedEventArgs e) => _ = _vm.ReRecognizeAsync();

    private void CopyText_Click(object sender, RoutedEventArgs e) => _ = _vm.CopyTextAsync();

    private void Clear_Click(object sender, RoutedEventArgs e) => _vm.Clear();

    // 应用级未处理异常呈现到状态栏（不弹模态对话框）
    public void ShowFatalError(string message)
    {
        EngineStatus.Text = "错误：" + message;
        EngineStatus.Foreground = (Brush)FindResource("DangerBrush");
    }
}
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using wee.Ocr.Imaging;
using wee.Ocr.Infrastructure;
using wee.Ocr.Input;
using wee.Ocr.Ocr;

namespace wee.Ocr.ViewModels;

// 唯一 ViewModel：图片、文本、状态、开关与四个动作的编排。
// 识别在后台跑，await 后续回到 UI 线程，属性可直接赋值。
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly OcrService _service = new();
    private readonly Brush _accent;
    private readonly Brush _secondary;
    private readonly Brush _danger;

    private SourceImage? _current;
    private int _generation;          // 每次导入自增；识别返回时若代际已变则丢弃结果（识别中导入新图以新图为准）
    private bool _engineReady;
    private bool _engineFailed;
    private bool _pendingRecognize;   // 引擎未就绪时登记的待执行识别

    public MainViewModel(Settings.AppSettings settings)
    {
        _wrapEnabled = settings.WrapEnabled;
        _monoEnabled = settings.MonoEnabled;
        _gpuEnabled = settings.GpuEnabled;
        _accent = (Brush)Application.Current.FindResource("AccentBrush");
        _secondary = (Brush)Application.Current.FindResource("TextSecondaryBrush");
        _danger = (Brush)Application.Current.FindResource("DangerBrush");
        SetEngineStatus("引擎：加载中", _secondary);
    }

    // ===== 绑定属性 =====
    private BitmapSource? _preview;
    public BitmapSource? Preview
    {
        get => _preview;
        private set { if (SetField(ref _preview, value)) { OnPropertyChanged(nameof(HasImage)); RefreshCommands(); } }
    }
    public bool HasImage => _preview is not null;

    private string _resultText = "";
    public string ResultText
    {
        get => _resultText;
        private set { if (SetField(ref _resultText, value)) RefreshCommands(); }
    }

    private string _engineStatus = "";
    public string EngineStatus { get => _engineStatus; private set => SetField(ref _engineStatus, value); }

    private Brush _engineStatusBrush = Brushes.Gray;
    public Brush EngineStatusBrush { get => _engineStatusBrush; private set => SetField(ref _engineStatusBrush, value); }

    private string _timeStatus = "耗时：—";
    public string TimeStatus { get => _timeStatus; private set => SetField(ref _timeStatus, value); }

    private string _lineStatus = "行数：—";
    public string LineStatus { get => _lineStatus; private set => SetField(ref _lineStatus, value); }

    private bool _wrapEnabled = true;
    public bool WrapEnabled { get => _wrapEnabled; set => SetField(ref _wrapEnabled, value); }

    private bool _monoEnabled = true;
    public bool MonoEnabled { get => _monoEnabled; set => SetField(ref _monoEnabled, value); }

    private bool _gpuEnabled = true;
    public bool GpuEnabled { get => _gpuEnabled; private set => SetField(ref _gpuEnabled, value); }

    private bool _isBusy;
    public bool IsBusy { get => _isBusy; private set { if (SetField(ref _isBusy, value)) RefreshCommands(); } }

    public bool CanReRecognize => !IsBusy && ((_engineReady && HasImage) || _engineFailed);
    public bool CanCopy => !string.IsNullOrEmpty(ResultText);

    private void RefreshCommands()
    {
        OnPropertyChanged(nameof(CanReRecognize));
        OnPropertyChanged(nameof(CanCopy));
    }

    private void SetEngineStatus(string text, Brush brush)
    {
        EngineStatus = text;
        EngineStatusBrush = brush;
    }

    // ===== 生命周期 =====
    public async Task InitializeAsync()
    {
        SetEngineStatus("引擎：加载中", _secondary);
        try
        {
            await _service.LoadAsync(GpuEnabled);
            _engineReady = true;
            _engineFailed = false;
            SetEngineStatus("引擎：就绪", _accent);
            RefreshCommands();
            if (_pendingRecognize && _current is not null)
            {
                _pendingRecognize = false;
                await RecognizeCurrentAsync(_generation);
            }
        }
        catch (Exception ex)
        {
            _engineReady = false;
            _engineFailed = true;
            SetEngineStatus("引擎加载失败：" + ex.Message, _danger);
            RefreshCommands();
        }
    }

    // ===== 四个输入入口 =====
    public void ImportFromFile(string path)
    {
        try
        {
            ImportImage(ImageLoader.LoadFromFile(path));
        }
        catch (Exception ex)
        {
            ShowError(ex.Message);
        }
    }

    public void ImportFromClipboard(bool silent)
    {
        try
        {
            var image = ClipboardReader.TryReadImage();
            if (image is null)
            {
                if (!silent) ShowError("剪贴板里没有图片");
                return;
            }
            ImportImage(image);
        }
        catch (Exception ex)
        {
            if (!silent) ShowError(ex.Message);
        }
    }

    private void ImportImage(SourceImage image)
    {
        _current?.Dispose();           // 先释放旧缓冲，避免连续导入大图内存翻倍
        _current = image;
        _generation++;
        Preview = image.Preview;
        ResultText = "";
        TimeStatus = "耗时：—";
        LineStatus = "行数：—";

        if (_engineReady)
            _ = RecognizeCurrentAsync(_generation);
        else
            _pendingRecognize = true;  // 引擎就绪后自动执行，无需用户再点
    }

    public void Clear()
    {
        _current?.Dispose();
        _current = null;
        _generation++;
        _pendingRecognize = false;
        Preview = null;
        ResultText = "";
        TimeStatus = "耗时：—";
        LineStatus = "行数：—";
        if (_engineReady) SetEngineStatus("引擎：就绪", _accent);
    }

    // ===== 动作 =====
    public async Task ReRecognizeAsync()
    {
        if (IsBusy) return;
        if (!_engineReady)
            await ReloadEngineAsync();   // 引擎失败时点击触发重新加载
        if (_engineReady && _current is not null)
            await RecognizeCurrentAsync(_generation);
    }

    public async Task CopyTextAsync()
    {
        if (string.IsNullOrEmpty(ResultText)) return;
        bool ok = false;
        for (int attempt = 0; attempt < 3 && !ok; attempt++)
        {
            try
            {
                // 必须以复制模式提交：本工具关窗即退出，SetText 的数据对象随进程消失会丢内容
                Clipboard.SetDataObject(ResultText, true);
                ok = true;
            }
            catch (COMException) { Thread.Sleep(30); }
            catch (ExternalException) { Thread.Sleep(30); }
        }
        if (!ok) { ShowError("剪贴板被占用，复制失败"); return; }

        SetEngineStatus($"已复制 {ResultText.Length} 个字符", _accent);
        await Task.Delay(2000);
        if (_engineReady && !IsBusy) SetEngineStatus("引擎：就绪", _accent);
    }

    // 「GPU 加速」开关：切换重载引擎，已有图片则重识别
    public async Task SetGpuAsync(bool useGpu)
    {
        GpuEnabled = useGpu;
        await ReloadEngineAsync();
        if (_engineReady && _current is not null)
            await RecognizeCurrentAsync(_generation);
    }

    private async Task ReloadEngineAsync()
    {
        _engineReady = false;
        SetEngineStatus("引擎：加载中", _secondary);
        RefreshCommands();
        try
        {
            await _service.ReloadAsync(GpuEnabled);
            _engineReady = true;
            _engineFailed = false;
            SetEngineStatus("引擎：就绪", _accent);
        }
        catch (Exception ex)
        {
            _engineFailed = true;
            SetEngineStatus("引擎加载失败：" + ex.Message, _danger);
        }
        RefreshCommands();
    }

    private async Task RecognizeCurrentAsync(int generation)
    {
        if (_current is null || !_engineReady) return;
        IsBusy = true;
        SetEngineStatus("识别中", _accent);
        try
        {
            var outcome = await _service.RecognizeAsync(_current);
            if (generation != _generation) return;   // 已被新图取代，丢弃
            ResultText = outcome.Text;
            TimeStatus = $"耗时：{outcome.ElapsedMs} ms";
            LineStatus = $"行数：{outcome.LineCount}";
            SetEngineStatus("引擎：就绪", _accent);
        }
        catch (Exception ex)
        {
            if (generation != _generation) return;
            ShowError("识别失败：" + ex.Message);
        }
        finally
        {
            if (generation == _generation) IsBusy = false;
        }
    }

    // 错误可见且不崩溃：状态栏与右侧文本区显示同一句可读提示，不弹模态对话框
    private void ShowError(string message)
    {
        SetEngineStatus(message, _danger);
        ResultText = message;
        TimeStatus = "耗时：—";
        LineStatus = "行数：—";
    }

    // 短暂提示（如拖入多文件时“已忽略其余文件”），两秒后恢复
    public async void ShowNote(string text)
    {
        SetEngineStatus(text, _accent);
        await Task.Delay(2000);
        if (_engineReady && !IsBusy) SetEngineStatus("引擎：就绪", _accent);
    }

    public void Dispose()
    {
        _current?.Dispose();
        _service.Dispose();   // 释放可能持有的 GPU 资源
    }
}
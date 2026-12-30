using System.Diagnostics;
using System.Reflection;
using Sdcb.SimdPaddleOCR;
using Sdcb.SimdPaddleOCR.Models.ChineseV6Small;
using wee.Ocr.Imaging;

namespace wee.Ocr.Ocr;

// 引擎加载、配置、单任务闸门、调用、结果整形。引擎实例全程复用，绝不每张图重载模型。
// 配置取 M1 定值：LimitSideLength=1600、SpaceGapRatio=0.3、会话池 1/2/2、线程 2/4/2。
public sealed class OcrService : IDisposable
{
    private PaddleOcrAll? _ocr;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private bool _requestedGpu;

    public bool IsReady => _ocr is not null;

    // 实际后端：GpuCapable 是 internal（无公开 API），反射读取（版本锁定 3.0.0）；
    // 读不到时回退到配置意图（Auto→GPU 优先 / CpuOnly→CPU）。上游升级若改名会静默回退。
    public bool IsGpu
    {
        get
        {
            try
            {
                var cl = _ocr?.Classifier;
                if (cl is null) return _requestedGpu;
                var prop = cl.GetType().GetProperty("GpuCapable",
                    BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
                if (prop is not null) return prop.GetValue(cl) is true;
            }
            catch { }
            return _requestedGpu;
        }
    }

    public async Task LoadAsync(bool useGpu)
    {
        _requestedGpu = useGpu;
        var backend = useGpu ? OcrBackend.Auto : OcrBackend.Cpu;
        var options = new PaddleOcrOptions
        {
            LineWorkerCount = 2,
            DetIntraOpThreads = 4,
            PreprocessWorkerCount = 2,
            SpaceGapRatio = 0.3f,
            UseDirectionClassification = true,
            Detector = new PaddleOcrDetectorOptions { MaxPooledSessions = 1, LimitSideLength = 1600, Backend = backend },
            Classifier = new PaddleOcrClassifierOptions { MaxPooledSessions = 2, Backend = backend },
            Recognizer = new PaddleOcrRecognizerOptions { MaxPooledSessions = 2, Backend = backend },
        };
        _ocr = await PaddleOcrAll.LoadAsync(ChineseV6SmallModels.Default, options);
    }

    // 后端是加载时配置（init-only），切换须重载。走闸门确保不与正在跑的识别竞争 Dispose。
    public async Task ReloadAsync(bool useGpu)
    {
        await _gate.WaitAsync();
        try
        {
            _ocr?.Dispose();
            _ocr = null;
            await LoadAsync(useGpu);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<OcrOutcome> RecognizeAsync(SourceImage image)
    {
        await _gate.WaitAsync();
        try
        {
            var ocr = _ocr ?? throw new InvalidOperationException("引擎未就绪");
            var sw = Stopwatch.StartNew();
            // 同步 CPU 密集放 Task.Run，不占 UI 线程；整个 Run 期间不得释放/Dispose 源图像素
            var result = await Task.Run(() =>
                ocr.Run(image.Pixels, image.Width, image.Height, image.Stride, ImagePixelFormat.Bgr24));
            sw.Stop();
            return new OcrOutcome(result.Text, result.Lines.Length, sw.ElapsedMilliseconds);
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Dispose()
    {
        _ocr?.Dispose();
        _gate.Dispose();
    }
}
using System.Diagnostics;
using Sdcb.SimdPaddleOCR;
using Sdcb.SimdPaddleOCR.Models.ChineseV6Small;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;

// M1 基准：对同一批图跑多组配置，输出耗时/行数/置信度/峰值内存。
// 用法: wee.Ocr.Bench <图片...> [--limit=960] [--workers=2] [--gap=0] [--backend=auto|cpu] [--repeat=3]

int limit = 1600, workers = 2, repeat = 3, detThreads = 4;
float gap = 0.3f;
bool cpuOnly = false;
var images = new List<string>();

foreach (var arg in args)
{
    if (arg.StartsWith("--limit=")) limit = int.Parse(arg[8..]);
    else if (arg.StartsWith("--workers=")) workers = int.Parse(arg[10..]);
    else if (arg.StartsWith("--gap=")) gap = float.Parse(arg[6..]);
    else if (arg.StartsWith("--repeat=")) repeat = int.Parse(arg[9..]);
    else if (arg.StartsWith("--det-threads=")) detThreads = int.Parse(arg[14..]);
    else if (arg == "--backend=cpu") cpuOnly = true;
    else if (arg == "--backend=auto") cpuOnly = false;
    else images.Add(arg);
}

if (images.Count == 0)
{
    Console.WriteLine("用法: wee.Ocr.Bench <图片...> [--limit=960] [--workers=2] [--gap=0] [--backend=auto|cpu] [--repeat=3]");
    return 1;
}

Console.WriteLine($"配置: LimitSideLength={limit} LineWorkerCount={workers} SpaceGapRatio={gap} Backend={(cpuOnly ? "Cpu" : "Auto")} DetIntraOpThreads={detThreads} repeat={repeat}");

var backend = cpuOnly ? OcrBackend.Cpu : OcrBackend.Auto;
var options = new PaddleOcrOptions
{
    LineWorkerCount = workers,
    DetIntraOpThreads = detThreads,
    PreprocessWorkerCount = 2,
    SpaceGapRatio = gap,
    UseDirectionClassification = true,
    Detector = new PaddleOcrDetectorOptions { MaxPooledSessions = 1, LimitSideLength = limit, Backend = backend },
    Classifier = new PaddleOcrClassifierOptions { MaxPooledSessions = 2, Backend = backend },
    Recognizer = new PaddleOcrRecognizerOptions { MaxPooledSessions = 2, Backend = backend },
};

var loadWatch = Stopwatch.StartNew();
using PaddleOcrAll ocr = await PaddleOcrAll.LoadAsync(ChineseV6SmallModels.Default, options);
loadWatch.Stop();
Console.WriteLine($"引擎加载: {loadWatch.ElapsedMilliseconds} ms");

// 预热一张，避免首次推理/JIT 干扰测量
using (var warm = ImageCodecs.Decode(File.ReadAllBytes(images[0]), PixelFormat.Bgr24,
    new DecodeOptions { ApplyOrientation = true }))
{
    ocr.Run(warm.Pixels, warm.Width, warm.Height, warm.Stride);
}
Console.WriteLine("预热完成");

var allElapsed = new List<double>();
foreach (var path in images)
{
    byte[] data = File.ReadAllBytes(path);
    using var image = ImageCodecs.Decode(data, PixelFormat.Bgr24,
        new DecodeOptions { ApplyOrientation = true });

    var runs = new List<long>();
    PaddleOcrResult? result = null;
    for (int i = 0; i < repeat; i++)
    {
        var sw = Stopwatch.StartNew();
        result = ocr.Run(image.Pixels, image.Width, image.Height, image.Stride);
        sw.Stop();
        runs.Add(sw.ElapsedMilliseconds);
    }
    runs.Sort();
    long median = runs[runs.Count / 2];
    allElapsed.Add(median);

    Console.WriteLine();
    Console.WriteLine($"=== {Path.GetFileName(path)} ({image.Width}x{image.Height}) ===");
    Console.WriteLine($"耗时中位数: {median} ms (各次: {string.Join(", ", runs)})");
    Console.WriteLine($"行数: {result!.Lines.Length}  检测框: {result.DetectedCount}  检测缩放: {result.DetectorResizedWidth}x{result.DetectorResizedHeight}");
    foreach (var line in result.Lines)
    {
        Console.WriteLine($"  [{line.RecognitionScore:F3}] {line.Text}");
    }
}

var proc = Process.GetCurrentProcess();
Console.WriteLine();
Console.WriteLine($"全部图片耗时中位数均值: {allElapsed.Average():F1} ms");
Console.WriteLine($"峰值工作集: {proc.PeakWorkingSet64 / 1024.0 / 1024.0:F1} MB");
return 0;
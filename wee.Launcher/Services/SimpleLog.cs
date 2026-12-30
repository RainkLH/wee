using System.IO;

namespace wee.Launcher.Services;

/// <summary>
/// 极简文件日志：写到 <see cref="DataDirectory"/>/logs/launcher.log。
/// 存在的意义是让"剪切板读不到""热键注册失败"这类静默失败至少留下痕迹。
/// 任何写入失败都自行吞掉——日志绝不能把宿主拖崩。
/// </summary>
internal static class SimpleLog
{
    private const int MaxBytes = 512 * 1024;
    private static readonly object _gate = new();
    private static readonly bool DebugEnabled =
        string.Equals(Environment.GetEnvironmentVariable("WEE_DEBUG"), "1",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>与 Memo/TodoList 的 DatabaseService 保持同一个数据目录约定。</summary>
    public static string DataDirectory
    {
        get
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wee");
            Directory.CreateDirectory(dir);
            return dir;
        }
    }

    public static void Info(string message) => Write("INFO ", message);

    public static void Warn(string message) => Write("WARN ", message);

    /// <summary>
    /// 诊断级日志：默认不落盘，设环境变量 <c>WEE_DEBUG=1</c> 后开启。
    /// 用来查"剪切板到底有没有收到通知""前台切换成没成功"这类只在现场才出现的问题。
    /// </summary>
    public static void Debug(string message)
    {
        if (DebugEnabled) Write("DEBUG", message);
    }

    public static void Error(string message, Exception? ex = null)
        => Write("ERROR", ex == null ? message : $"{message} | {ex.GetType().Name}: {ex.Message}");

    private static void Write(string level, string message)
    {
        try
        {
            lock (_gate)
            {
                var path = Path.Combine(DataDirectory, "logs", "launcher.log");
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);

                // 超限直接截断，不滚动多份文件
                if (File.Exists(path) && new FileInfo(path).Length > MaxBytes)
                    File.Delete(path);

                File.AppendAllText(path,
                    $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} {level} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // 吞掉：日志失败不影响功能
        }
    }
}

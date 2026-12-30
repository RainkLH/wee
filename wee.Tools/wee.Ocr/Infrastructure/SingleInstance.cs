using System.IO;
using System.IO.Pipes;

namespace wee.Ocr.Infrastructure;

// 单实例：Mutex 判定 + 命名管道传意图（与 wee.Launcher/TodoList/Memo 同一套做法）。
// 第二实例通知第一实例"重读剪贴板并激活窗口"后自己退出——多开会让每进程各加载一份
// ~30 MB 模型并各占推理内存，与 NFR-05 冲突。管道只在启动瞬间传一条消息，不承载识别数据。
public sealed class SingleInstance : IDisposable
{
    private const string MutexName = @"Global\wee.Ocr.Singleton";
    private const string PipeName = "wee.Ocr.IPC";
    public const string ShowClipboardMessage = "SHOW_CLIPBOARD";

    private Mutex? _mutex;
    private bool _ownsMutex;
    private CancellationTokenSource? _cts;

    // 返回 true 表示本实例是首实例；false 表示已通知首实例，调用方应退出
    public bool TryAcquire()
    {
        _mutex = new Mutex(true, MutexName, out bool createdNew);
        if (createdNew)
        {
            _ownsMutex = true;
            return true;
        }

        try
        {
            using var client = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            client.Connect(1000);
            using var writer = new StreamWriter(client);
            writer.Write(ShowClipboardMessage);
            writer.Flush();
        }
        catch { /* 首实例可能正在退出，通知失败则静默退出 */ }

        return false;
    }

    public void StartServer(Action onShowClipboard)
    {
        _cts = new CancellationTokenSource();
        var token = _cts.Token;
        _ = Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    using var server = new NamedPipeServerStream(PipeName, PipeDirection.In);
                    await server.WaitForConnectionAsync(token);
                    using var reader = new StreamReader(server);
                    var msg = await reader.ReadToEndAsync(token);
                    if (msg == ShowClipboardMessage)
                        onShowClipboard();
                }
                catch (OperationCanceledException) { break; }
                catch { /* 单次连接失败不终止监听 */ }
            }
        }, token);
    }

    public void Dispose()
    {
        _cts?.Cancel();
        // 只有真正持有互斥体的实例才能释放：第二实例的 _mutex 虽存在但未拥有锁，
        // 无条件 ReleaseMutex 会抛 ApplicationException（兄弟项目实测的退出崩溃）
        try
        {
            if (_ownsMutex) _mutex?.ReleaseMutex();
        }
        catch { }
        finally
        {
            _mutex?.Dispose();
            _mutex = null;
        }
    }
}
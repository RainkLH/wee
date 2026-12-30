using System.Runtime.InteropServices;
using System.Windows;
using wee.Ocr.Imaging;

namespace wee.Ocr.Input;

// 剪贴板读取：启动读取与粘贴共用。FileDrop 优先（直接读原文件，画质最好），位图兜底。
// 剪贴板可能被其他进程短暂占用抛 COM 异常（CLIPBRD_E_CANT_OPEN），短重试 3 次×20ms
// （与 wee.Launcher ClipboardService 对齐）。须在 STA UI 线程调用。
public static class ClipboardReader
{
    public static SourceImage? TryReadImage()
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    var files = Clipboard.GetFileDropList();
                    if (files is not null)
                    {
                        foreach (var file in files)
                        {
                            if (!string.IsNullOrEmpty(file) && ImageLoader.IsSupported(file))
                                return ImageLoader.LoadFromFile(file);
                        }
                    }
                }

                if (Clipboard.ContainsImage())
                {
                    var bitmap = Clipboard.GetImage();
                    if (bitmap is not null)
                        return ImageLoader.LoadFromBitmapSource(bitmap);
                }

                return null;
            }
            catch (COMException)
            {
                Thread.Sleep(20);
            }
            catch (ExternalException)
            {
                Thread.Sleep(20);
            }
        }
        return null;
    }
}
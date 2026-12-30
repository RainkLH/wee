using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sdcb.SimdPaddleOCR;

namespace wee.Ocr.Imaging;

// 统一的图片表示：像素缓冲供引擎，预览 BitmapSource 供左侧 Image 绑定。
// 导入新图前必须先 Dispose 旧图，否则连续拖入几张 4K 图会让内存翻倍增长。
public sealed class SourceImage : IDisposable
{
    private byte[]? _pixels;
    private BitmapSource? _preview;

    public byte[] Pixels => _pixels ?? throw new ObjectDisposedException(nameof(SourceImage));
    public int Width { get; }
    public int Height { get; }
    public int Stride { get; }
    public ImagePixelFormat Format { get; }
    public BitmapSource Preview => _preview ?? throw new ObjectDisposedException(nameof(SourceImage));

    public SourceImage(byte[] pixels, int width, int height, int stride, ImagePixelFormat format)
    {
        // 调用方传入的已是独立拥有的新数组（解码器 .ToArray() 或新建缓冲），直接持有
        _pixels = pixels;
        Width = width;
        Height = height;
        Stride = stride;
        Format = format;

        var wpfFormat = format == ImagePixelFormat.Bgra32 ? PixelFormats.Bgra32 : PixelFormats.Bgr24;
        var preview = BitmapSource.Create(width, height, 96, 96, wpfFormat, null, _pixels, stride);
        preview.Freeze(); // 跨线程访问 + 降低开销
        _preview = preview;
    }

    public void Dispose()
    {
        // 丢弃引用让 GC 回收大缓冲；预览 Freeze 后无外部持有
        _pixels = null;
        _preview = null;
    }
}
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sdcb.SimdCodecs;
using Sdcb.SimdCodecs.Abstractions;
using Sdcb.SimdPaddleOCR;
using CodecPixelFormat = Sdcb.SimdCodecs.Abstractions.PixelFormat;

namespace wee.Ocr.Imaging;

// 解码入口。统一走 SimdCodecs：一次产出紧密排列的 Bgr24，ApplyOrientation 按 EXIF 旋转像素，
// 从构造上保证"预览正立、识别也正立"（规避 WPF 不自动应用 EXIF 方向导致的 R-06 不一致）。
// SimdCodecs 元包已覆盖 PNG/JPEG/BMP/GIF/TIFF/WebP 全部需求格式，无需再分 WPF/codec 两条路径。
public static class ImageLoader
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".tif", ".tiff", ".webp"
    };

    public static bool IsSupported(string path)
        => SupportedExtensions.Contains(Path.GetExtension(path));

    public static SourceImage LoadFromFile(string path)
    {
        if (!IsSupported(path))
            throw new NotSupportedException($"不支持的图片格式：{Path.GetExtension(path)}（支持 PNG/JPEG/BMP/GIF/TIFF/WebP）");

        byte[] data = File.ReadAllBytes(path);
        try
        {
            using PixelBuffer buffer = ImageCodecs.Decode(data, CodecPixelFormat.Bgr24,
                new DecodeOptions { ApplyOrientation = true });
            return new SourceImage(buffer.Pixels.ToArray(), buffer.Width, buffer.Height, buffer.Stride, ImagePixelFormat.Bgr24);
        }
        catch (NotSupportedException)
        {
            throw new NotSupportedException("不支持的图片格式（支持 PNG/JPEG/BMP/GIF/TIFF/WebP）");
        }
        catch (InvalidDataException)
        {
            throw new InvalidDataException("图片文件损坏或无法解码");
        }
    }

    // 剪贴板位图路径：拿到的是设备无关位图（可能已损失原始画质，Windows 剪贴板本身的限制），无 EXIF
    public static SourceImage LoadFromBitmapSource(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Bgr24, null, 0);
        int width = converted.PixelWidth, height = converted.PixelHeight;
        int stride = width * 3;
        byte[] pixels = new byte[stride * height];
        converted.CopyPixels(pixels, stride, 0);
        return new SourceImage(pixels, width, height, stride, ImagePixelFormat.Bgr24);
    }
}
using System.IO;
using System.Text.Json;
using System.Windows;

namespace wee.Ocr.Settings;

// 用户设置：单个 JSON 文件，落在 %LocalAppData%\wee\ocr_settings.json（沿用仓库约定）。
// OCR 相关只此一个文件：后端模式 + 窗口几何 + 分栏比例。启动缺失则创建，关窗写一次；
// 文件损坏静默回退默认，不弹错误框。
public sealed class AppSettings
{
    public double Width { get; set; } = 1000;
    public double Height { get; set; } = 640;
    public double Left { get; set; } = double.NaN;   // NaN → 居中屏幕
    public double Top { get; set; } = double.NaN;
    public double LeftPaneFraction { get; set; } = 0.5;

    // 后端模式：false = Auto（有 GPU 用 GPU、无 GPU 用 CPU，GPU 优先）；true = 仅 CPU（省内存）
    public bool CpuOnly { get; set; } = false;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "wee", "ocr_settings.json");

    public static AppSettings Load()
    {
        bool exists = File.Exists(SettingsPath);
        AppSettings settings;
        try
        {
            settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new AppSettings();
        }
        catch
        {
            settings = new AppSettings();   // 不存在或损坏：静默回退默认
        }

        // 屏幕外检测：保存的坐标不在当前虚拟屏幕范围（外扩 200，沿用 wee.Memo 判据）则重置居中
        if (!double.IsNaN(settings.Left) && !double.IsNaN(settings.Top))
        {
            double vsLeft = SystemParameters.VirtualScreenLeft - 200;
            double vsTop = SystemParameters.VirtualScreenTop - 200;
            double vsRight = SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth + 200;
            double vsBottom = SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight + 200;
            if (settings.Left < vsLeft || settings.Left > vsRight || settings.Top < vsTop || settings.Top > vsBottom)
            {
                settings.Left = double.NaN;
                settings.Top = double.NaN;
            }
        }

        if (settings.LeftPaneFraction is <= 0.1 or >= 0.9) settings.LeftPaneFraction = 0.5;

        if (!exists) settings.Save();   // 启动时缺失则创建
        return settings;
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(SettingsPath)!;
            Directory.CreateDirectory(dir);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* 写失败静默，不阻止退出 */ }
    }
}
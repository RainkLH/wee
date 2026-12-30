using System.Text.Json.Serialization;

namespace wee.Launcher.Models;

public class AppInfo
{
    public string Name { get; set; } = "";
    public string ShortKey { get; set; } = "";
    public string Exectutor { get; set; } = "";
    public string? Args { get; set; }
    public string? WorkDir { get; set; }
    public string? IconPath { get; set; }

    [JsonIgnore]
    public string? IconSource { get; private set; }

    public AppInfo InitIconImage()
    {
        if (!string.IsNullOrEmpty(this.IconPath))
        {
            try
            {
                var fullPath = Path.GetFullPath(this.IconPath);
                if (File.Exists(fullPath))
                {
                    this.IconSource = fullPath;
                }
                else
                {
                    var relativePath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, this.IconPath));
                    if (File.Exists(relativePath))
                    {
                        this.IconSource = relativePath;
                    }
                }
            }
            catch { }
        }
        else
        {
            try
            {
                Icon? icon = System.Drawing.Icon.ExtractAssociatedIcon(this.Exectutor);
                if (icon != null)
                {
                    var tempDir = Path.Combine(Path.GetTempPath(), "wee_Icons");
                    Directory.CreateDirectory(tempDir);
                    var tempFile = Path.Combine(tempDir, $"{Math.Abs(this.Exectutor.GetHashCode())}.png");
                    if (!File.Exists(tempFile))
                        icon.ToBitmap().Save(tempFile, System.Drawing.Imaging.ImageFormat.Png);
                    this.IconSource = tempFile;
                }
            }
            catch { }
        }
        return this;
    }
}

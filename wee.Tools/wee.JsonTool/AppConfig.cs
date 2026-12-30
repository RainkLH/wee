using System.IO;
using System.Text.Json;

namespace wee.JsonTool;

public class AppConfig
{
    public string VsCodePath { get; set; } = "";
    public string WorkDirectory { get; set; } = "";

    private static readonly string ConfigFilePath = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory, "config.ini");

    public static AppConfig Load()
    {
        var config = new AppConfig();

        if (!File.Exists(ConfigFilePath))
        {
            config.VsCodePath = FindVsCodePath();
            config.WorkDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "JsonWorkspace");
            config.Save();
            return config;
        }

        var lines = File.ReadAllLines(ConfigFilePath);
        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith("#") || trimmed.Length == 0) continue;

            var sepIndex = trimmed.IndexOf('=');
            if (sepIndex < 0) continue;

            var key = trimmed[..sepIndex].Trim();
            var value = trimmed[(sepIndex + 1)..].Trim();

            if (key == "VsCodePath")
                config.VsCodePath = value;
            else if (key == "WorkDirectory")
                config.WorkDirectory = value;
        }

        return config;
    }

    public void Save()
    {
        var lines = new[]
        {
            "# wee.JsonTool Configuration",
            $"VsCodePath={VsCodePath}",
            $"WorkDirectory={WorkDirectory}"
        };
        File.WriteAllLines(ConfigFilePath, lines);
    }

    private static string FindVsCodePath()
    {
        var candidates = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs", "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
                "Microsoft VS Code", "Code.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "Microsoft VS Code", "Code.exe"),
        };

        foreach (var path in candidates)
        {
            if (File.Exists(path))
                return path;
        }

        // Try PATH lookup
        try
        {
            var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = "where",
                Arguments = "code",
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true
            });
            if (process != null)
            {
                var output = process.StandardOutput.ReadLine();
                process.WaitForExit();
                if (!string.IsNullOrEmpty(output) && File.Exists(output))
                    return output;
            }
        }
        catch { }

        return "";
    }
}
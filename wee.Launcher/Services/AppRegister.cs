using System.Text.Encodings.Web;
using System.Text.Json;
using wee.Launcher.Models;

namespace wee.Launcher.Services;

public static class AppRegister
{
    private const string AppInfoListFileName = "AppInfoList";
    private static List<AppInfo>? _apps;
    public static List<AppInfo> Apps => _apps ??= InitAppInfos();

    private static string GetConfigPath()
    {
        string baseDir = AppDomain.CurrentDomain.BaseDirectory;
        return Path.Combine(baseDir, $"{AppInfoListFileName}.json");
    }

    private static List<AppInfo> InitAppInfos()
    {
        string filePath = GetConfigPath();
        if (!File.Exists(filePath))
            return new List<AppInfo>();

        try
        {
            string json = File.ReadAllText(filePath);
            var list = JsonSerializer.Deserialize<List<AppInfo>>(json);
            if (list != null)
                list.AsParallel().ForAll(x => x.InitIconImage());
            return list ?? new List<AppInfo>();
        }
        catch
        {
            try
            {
                string errorPath = filePath + ".error";
                if (File.Exists(errorPath)) File.Delete(errorPath);
                File.Move(filePath, errorPath);
            }
            catch { }
            return new List<AppInfo>();
        }
    }

    private static void SaveToFile()
    {
        string filePath = GetConfigPath();
        var options = new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        string json = JsonSerializer.Serialize(Apps, options);
        File.WriteAllText(filePath, json);
    }

    public static string RegistAppinfo(string shortKey, string name, string executor, string args, string? workDir = null, string? icon = null)
    {
        var app = Apps.FirstOrDefault(x => x.Exectutor == executor && x.Args == args);
        if (app != null)
            return $"Same application has registed. Name is {app.Name}, shortkey is {app.ShortKey}";

        try
        {
            var newApp = new AppInfo
            {
                ShortKey = shortKey,
                Name = name,
                Exectutor = executor,
                Args = args,
                WorkDir = workDir,
                IconPath = icon ?? string.Empty
            };
            Apps.Add(newApp.InitIconImage());
            SaveToFile();
            return string.Empty;
        }
        catch (Exception ex)
        {
            return $"Failed to register app: {ex.Message}";
        }
    }

    public static bool RemoveApp(AppInfo app)
    {
        var removed = Apps.RemoveAll(x => x.Exectutor == app.Exectutor && x.Args == app.Args);
        if (removed > 0)
        {
            SaveToFile();
            return true;
        }
        return false;
    }

    public static string UpdateApp(AppInfo original, string shortKey, string name, string executor, string args, string? workDir, string? icon)
    {
        try
        {
            original.ShortKey = shortKey;
            original.Name = name;
            original.Exectutor = executor;
            original.Args = args;
            original.WorkDir = workDir;
            original.IconPath = icon ?? string.Empty;
            original.InitIconImage();
            SaveToFile();
            return string.Empty;
        }
        catch (Exception ex)
        {
            return $"Failed to update app: {ex.Message}";
        }
    }

    public static void Refresh()
    {
        _apps = null;
        _ = Apps;
    }
}

using System.Diagnostics;
using wee.Launcher.Models;

namespace wee.Launcher.Services;

public static class AppRunner
{
    public static string RunApp(AppInfo app)
    {
        if (app == null || string.IsNullOrWhiteSpace(app.Exectutor))
            return "执行程序路径不能为空";

        string? dir = string.Empty;
        try
        {
            dir = string.IsNullOrEmpty(app.WorkDir) ? Path.GetDirectoryName(app.Exectutor) : app.WorkDir;
        }
        catch { }

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = app.Exectutor,
                Arguments = app.Args ?? string.Empty,
                UseShellExecute = true
            };
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                startInfo.WorkingDirectory = dir;
            Process.Start(startInfo);
        }
        catch (Exception ex)
        {
            return $"无法启动程序 {app.Name}: {ex.Message}";
        }
        return string.Empty;
    }
}

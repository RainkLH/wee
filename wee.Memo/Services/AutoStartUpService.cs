using System.Diagnostics;

namespace wee.Memo.Services;

public class AutoStartUpService
{
    private const string RegistryKeyName = "wee.Memo";
    private const string RegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void SetStartup()
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath))
            {
                MessageBox.Show("无法获取程序路径", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, true);
            if (key == null)
            {
                MessageBox.Show("无法访问注册表", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var currentValue = key.GetValue(RegistryKeyName) as string;
            if (currentValue == exePath) return;

            key.SetValue(RegistryKeyName, exePath);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"设置开机自启失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public static void CancelStartup()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, true);
            if (key == null) return;

            if (key.GetValue(RegistryKeyName) != null)
                key.DeleteValue(RegistryKeyName);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"取消开机自启失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public static bool IsStartupEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RegistryPath, false);
            if (key == null) return false;

            return key.GetValue(RegistryKeyName) != null;
        }
        catch
        {
            return false;
        }
    }
}

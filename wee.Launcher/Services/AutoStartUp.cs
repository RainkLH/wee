using Microsoft.Win32;

namespace wee.Launcher.Services;

public static class AutoStartUp
{
    public const string SoftWareName = "wee.Launcher";

    public static void SetStartWithStartUp()
    {
        string path = Environment.ProcessPath ?? "";
        try
        {
            using var rk2 = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            string? old_path = (string?)rk2.GetValue(SoftWareName);
            if (!path.Equals(old_path))
            {
                rk2.SetValue(SoftWareName, path);
                System.Windows.MessageBox.Show("设置开机自启成功", "wee");
            }
            else
            {
                System.Windows.MessageBox.Show("已设置过开机自启", "wee");
            }
        }
        catch (Exception e)
        {
            System.Windows.MessageBox.Show($"开机自启动设置失败:{e}", "wee");
        }
    }

    public static void CancelStartWithStartUp()
    {
        try
        {
            using var rk2 = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            rk2.DeleteValue(SoftWareName, false);
            System.Windows.MessageBox.Show("已取消开启自启", "wee");
        }
        catch (Exception e)
        {
            System.Windows.MessageBox.Show($"未能正常取消开机自启:{e}", "wee");
        }
    }
}

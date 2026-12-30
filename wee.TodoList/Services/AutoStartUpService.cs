namespace wee.TodoList.Services;

public class AutoStartUpService
{
    private const string KeyName = "wee.TodoList";

    public static void SetStartup()
    {
        var path = Environment.ProcessPath ?? "";
        try
        {
            using var rk = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            string? oldPath = (string?)rk.GetValue(KeyName);
            if (!path.Equals(oldPath))
            {
                rk.SetValue(KeyName, path);
                MessageBox.Show("设置开机自启成功", "wee");
            }
            else
            {
                MessageBox.Show("已设置过开机自启", "wee");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"开机自启动设置失败: {ex.Message}", "wee");
        }
    }

    public static void CancelStartup()
    {
        try
        {
            using var rk = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            rk.DeleteValue(KeyName, false);
            MessageBox.Show("已取消开机自启", "wee");
        }
        catch (Exception ex)
        {
            MessageBox.Show($"未能正常取消开机自启: {ex.Message}", "wee");
        }
    }

    public static bool IsStartupEnabled()
    {
        try
        {
            using var rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            return rk?.GetValue(KeyName) != null;
        }
        catch
        {
            return false;
        }
    }
}

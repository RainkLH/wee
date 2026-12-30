using System.Drawing;
using System.Windows;
using wee.Launcher.Services;
using wee.Launcher.Views;

namespace wee.Launcher;

public class NotifyIconViewModel : IDisposable
{
    private readonly System.Windows.Forms.NotifyIcon _notifyIcon;
    private readonly MainWindow _mainWindow;

    public NotifyIconViewModel(MainWindow mainWindow)
    {
        _mainWindow = mainWindow;

        _notifyIcon = new System.Windows.Forms.NotifyIcon();
        _notifyIcon.Icon = LoadIcon("yw.ico");
        _notifyIcon.Text = "wee";
        _notifyIcon.Visible = true;
        _notifyIcon.DoubleClick += (s, e) => _mainWindow.ToggleVisible();

        var menu = new System.Windows.Forms.ContextMenuStrip();

        var settingItem = new System.Windows.Forms.ToolStripMenuItem("Setting", LoadImage("Setting.png"));
        settingItem.DropDownItems.Add("注册开机自启", null, (s, e) => AutoStartUp.SetStartWithStartUp());
        settingItem.DropDownItems.Add("取消开机自启", null, (s, e) => AutoStartUp.CancelStartWithStartUp());
        settingItem.DropDownItems.Add("刷新App列表", null, (s, e) => AppRegister.Refresh());
        settingItem.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
        settingItem.DropDownItems.Add("取消当前置顶", null, (s, e) => AlwaysOnTopService.CancelCurrentTopMost());
        settingItem.DropDownItems.Add(new System.Windows.Forms.ToolStripSeparator());
        settingItem.DropDownItems.Add("查看App列表", null, (s, e) => OpenAppListWindow());
        settingItem.DropDownItems.Add("注册新App", null, (s, e) => OpenAppEditWindow());
        menu.Items.Add(settingItem);

        var awakeItem = new System.Windows.Forms.ToolStripMenuItem("Awake(Off)", LoadImage("CupOfTea.png"), AwakeMenuItem_Click);
        menu.Items.Add(awakeItem);

        menu.Items.Add("Close", LoadImage("Quit.png"), (s, e) =>
        {
            _notifyIcon.Visible = false;
            System.Windows.Application.Current.Shutdown();
        });

        _notifyIcon.ContextMenuStrip = menu;
    }

    private void OpenAppListWindow()
    {
        var window = new AppListWindow();
        window.Show();
    }

    private void OpenAppEditWindow()
    {
        var window = new AppEditWindow();
        window.Show();
    }

    private void AwakeMenuItem_Click(object? sender, EventArgs e)
    {
        if (sender is System.Windows.Forms.ToolStripMenuItem item)
        {
            AwakeService.Toggle();
            item.Text = AwakeService.IsAwake ? "Awake(On)" : "Awake(Off)";
            _notifyIcon.Icon = AwakeService.IsAwake ? LoadIcon("ywa.ico") : LoadIcon("yw.ico");
        }
    }

    private static Icon LoadIcon(string iconName)
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", iconName);
        if (File.Exists(path))
            return new Icon(path);
        return SystemIcons.Application;
    }

    private static Image? LoadImage(string imageName)
    {
        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Assets", imageName);
        if (File.Exists(path))
            return Image.FromFile(path);
        return null;
    }

    public void Dispose()
    {
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
    }
}
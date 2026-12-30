using System.Windows;
using System.Windows.Input;
using wee.Launcher.Models;
using wee.Launcher.Services;

namespace wee.Launcher.Views;

public partial class AppListWindow : Window
{
    public AppListWindow()
    {
        InitializeComponent();
        RefreshList();
    }

    private void RefreshList()
    {
        AppRegister.Refresh();
        AppListView.ItemsSource = null;
        AppListView.ItemsSource = AppRegister.Apps;
    }

    private void EditButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is AppInfo app)
        {
            var dialog = new AppEditWindow(app);
            dialog.Owner = this;
            dialog.ShowDialog();
            if (dialog.IsSaved)
                RefreshList();
        }
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is AppInfo app)
        {
            var result = System.Windows.MessageBox.Show(
                $"确定要删除「{app.Name}」吗？",
                "确认删除",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                AppRegister.RemoveApp(app);
                RefreshList();
            }
        }
    }

    private void OpenDirButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.Button btn && btn.Tag is AppInfo app)
        {
            try
            {
                var dir = string.IsNullOrEmpty(app.WorkDir)
                    ? System.IO.Path.GetDirectoryName(app.Exectutor)
                    : app.WorkDir;

                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = dir,
                        UseShellExecute = true,
                        Verb = "open"
                    });
                }
                else
                {
                    System.Windows.MessageBox.Show("目录不存在", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"无法打开目录: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        this.Close();
    }

    private void Border_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left)
            this.DragMove();
    }
}

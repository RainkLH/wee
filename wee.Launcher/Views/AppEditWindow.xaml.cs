using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using wee.Launcher.Models;
using wee.Launcher.Services;

namespace wee.Launcher.Views;

public partial class AppEditWindow : Window
{
    private readonly AppInfo? _editingApp;
    private string? _resolvedIconSource;
    private string _resolvedName = "";

    public bool IsSaved { get; private set; }

    public AppEditWindow()
    {
        InitializeComponent();
    }

    public AppEditWindow(AppInfo app) : this()
    {
        _editingApp = app;
        HeaderText.Text = "编辑 App";

        ExecutorBox.Text = app.Exectutor;
        ShortKeyBox.Text = app.ShortKey;
        NameBox.Text = app.Name;
        ArgsBox.Text = app.Args ?? "";
        WorkDirBox.Text = app.WorkDir ?? "";
        IconPathBox.Text = app.IconPath ?? "";

        TryResolveExecutor(app.Exectutor);
        UpdateIconPreview(app.IconPath);
    }

    private void ExecutorBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        TryResolveExecutor(ExecutorBox.Text.Trim());
    }

    private void TryResolveExecutor(string executorPath)
    {
        PreviewPanel.Visibility = Visibility.Collapsed;
        _resolvedIconSource = null;
        _resolvedName = "";

        if (string.IsNullOrWhiteSpace(executorPath) || !File.Exists(executorPath))
            return;

        try
        {
            var icon = System.Drawing.Icon.ExtractAssociatedIcon(executorPath);
            if (icon != null)
            {
                var tempDir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wee_Icons");
                Directory.CreateDirectory(tempDir);
                var tempFile = System.IO.Path.Combine(tempDir, $"edit_{Math.Abs(executorPath.GetHashCode())}.png");
                if (!File.Exists(tempFile))
                    icon.ToBitmap().Save(tempFile, System.Drawing.Imaging.ImageFormat.Png);

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(tempFile, UriKind.Absolute);
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                PreviewIcon.Source = bitmap;
                _resolvedIconSource = tempFile;
            }

            _resolvedName = System.IO.Path.GetFileNameWithoutExtension(executorPath);
            PreviewName.Text = _resolvedName;

            if (string.IsNullOrEmpty(NameBox.Text))
                NameBox.Text = _resolvedName;
            if (string.IsNullOrEmpty(ShortKeyBox.Text))
                ShortKeyBox.Text = _resolvedName.ToLower();

            PreviewPanel.Visibility = Visibility.Visible;

            if (_editingApp == null)
            {
                HeaderIcon.Source = PreviewIcon.Source;
                HeaderIcon.Visibility = Visibility.Visible;
            }
        }
        catch { }
    }

    private void IconPathBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        UpdateIconPreview(IconPathBox.Text.Trim());
    }

    private void UpdateIconPreview(string? iconPath)
    {
        if (string.IsNullOrWhiteSpace(iconPath) || !File.Exists(iconPath))
        {
            IconPreviewBorder.Visibility = Visibility.Collapsed;
            return;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.UriSource = new Uri(Path.GetFullPath(iconPath), UriKind.Absolute);
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.EndInit();
            IconPreviewImage.Source = bitmap;
            IconPreviewBorder.Visibility = Visibility.Visible;
        }
        catch
        {
            IconPreviewBorder.Visibility = Visibility.Collapsed;
        }
    }

    private void BrowseButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "可执行文件|*.exe;*.bat;*.cmd;*.msc|所有文件|*.*",
            Title = "选择程序"
        };

        if (!string.IsNullOrEmpty(ExecutorBox.Text))
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(ExecutorBox.Text);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    dialog.InitialDirectory = dir;
            }
            catch { }
        }

        if (dialog.ShowDialog() == true)
        {
            ExecutorBox.Text = dialog.FileName;
        }
    }

    private void BrowseIconButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "图片文件|*.png;*.ico;*.bmp;*.jpg;*.jpeg;*.gif|所有文件|*.*",
            Title = "选择图标"
        };

        if (!string.IsNullOrEmpty(IconPathBox.Text))
        {
            try
            {
                var dir = System.IO.Path.GetDirectoryName(IconPathBox.Text);
                if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
                    dialog.InitialDirectory = dir;
            }
            catch { }
        }

        if (dialog.ShowDialog() == true)
        {
            IconPathBox.Text = dialog.FileName;
        }
    }

    private void SaveButton_Click(object sender, RoutedEventArgs e)
    {
        var executor = ExecutorBox.Text.Trim();
        var shortKey = ShortKeyBox.Text.Trim();
        var name = NameBox.Text.Trim();
        var args = ArgsBox.Text.Trim();
        var workDir = WorkDirBox.Text.Trim();
        var iconPath = IconPathBox.Text.Trim();

        if (string.IsNullOrWhiteSpace(executor))
        {
            System.Windows.MessageBox.Show("请输入程序路径", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(shortKey))
        {
            System.Windows.MessageBox.Show("请输入快捷搜索键", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        if (string.IsNullOrWhiteSpace(name))
        {
            System.Windows.MessageBox.Show("请输入名称", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        string error;
        if (_editingApp != null)
        {
            error = AppRegister.UpdateApp(_editingApp, shortKey, name, executor, args,
                string.IsNullOrWhiteSpace(workDir) ? null : workDir,
                string.IsNullOrWhiteSpace(iconPath) ? null : iconPath);
        }
        else
        {
            error = AppRegister.RegistAppinfo(shortKey, name, executor, args,
                string.IsNullOrWhiteSpace(workDir) ? null : workDir,
                string.IsNullOrWhiteSpace(iconPath) ? null : iconPath);
        }

        if (string.IsNullOrEmpty(error))
        {
            IsSaved = true;
            this.Close();
        }
        else
        {
            System.Windows.MessageBox.Show(error, "保存失败", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CancelButton_Click(object sender, RoutedEventArgs e)
    {
        this.Close();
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

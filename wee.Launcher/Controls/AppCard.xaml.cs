using System.Windows;
using System.Windows.Input;
using wee.Launcher.Models;

namespace wee.Launcher.Controls;

public partial class AppCard
{
    public static readonly DependencyProperty AppInfoProperty =
        DependencyProperty.Register(nameof(AppInfo), typeof(AppInfo), typeof(AppCard), new PropertyMetadata(null, OnAppInfoChanged));

    public static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(nameof(IsSelected), typeof(bool), typeof(AppCard), new PropertyMetadata(false));

    public AppInfo? AppInfo
    {
        get => (AppInfo?)GetValue(AppInfoProperty);
        set => SetValue(AppInfoProperty, value);
    }

    public bool IsSelected
    {
        get => (bool)GetValue(IsSelectedProperty);
        set => SetValue(IsSelectedProperty, value);
    }

    public event EventHandler<AppInfo?>? AppClicked;

    public AppCard()
    {
        InitializeComponent();
    }

    private static void OnAppInfoChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AppCard card && e.NewValue is AppInfo info)
        {
            card.NameText.Text = info.Name;
            if (!string.IsNullOrEmpty(info.IconSource) && File.Exists(info.IconSource))
            {
                var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(info.IconSource, UriKind.Absolute);
                bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                card.IconImage.Source = bitmap;
            }
        }
    }

    private void Border_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        AppClicked?.Invoke(this, AppInfo);
    }
}

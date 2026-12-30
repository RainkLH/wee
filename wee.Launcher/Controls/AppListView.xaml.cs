using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using wee.Launcher.Models;

namespace wee.Launcher.Controls;

public partial class AppListView : System.Windows.Controls.UserControl
{
    private int _selectedIndex;
    private List<AppInfo> _dataSource = new();
    private readonly List<AppCard> _appCards = new();
    private readonly Dictionary<int, AppInfo> _appDict = new();

    public event EventHandler<AppInfo?>? OnAppInfoSelected;

    public static readonly DependencyProperty DataSourceProperty =
        DependencyProperty.Register(nameof(DataSource), typeof(List<AppInfo>), typeof(AppListView), new PropertyMetadata(null, OnDataSourceChanged));

    public List<AppInfo>? DataSource
    {
        get => (List<AppInfo>?)GetValue(DataSourceProperty);
        set => SetValue(DataSourceProperty, value);
    }

    public AppListView()
    {
        InitializeComponent();
    }

    private static void OnDataSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AppListView view)
            view.RefreshDataSource(e.NewValue as List<AppInfo>);
    }

    public bool HandleKeyPress(Key key)
    {
        if (_dataSource == null || !_dataSource.Any())
            return false;

        if (key == Key.Enter)
        {
            RaiseAppSelected();
        }
        else
        {
            if (key == Key.Right && (_selectedIndex + 1) < _dataSource.Count)
                _selectedIndex++;
            else if (key == Key.Left && _selectedIndex > 0)
                _selectedIndex--;
            else if (key == Key.Down)
            {
                var cols = GetColumns();
                if (_selectedIndex + cols < _dataSource.Count)
                    _selectedIndex += cols;
            }
            else if (key == Key.Up)
            {
                var cols = GetColumns();
                if (_selectedIndex - cols >= 0)
                    _selectedIndex -= cols;
            }
            RefreshSelectedState();
        }
        return _dataSource?.Any() ?? false;
    }

    private int GetColumns()
    {
        if (ItemsPanel.ActualWidth <= 0) return 5;
        return (int)(ItemsPanel.ActualWidth / 80);
    }

    private void RefreshDataSource(List<AppInfo>? data)
    {
        _dataSource = data ?? new List<AppInfo>();
        _selectedIndex = 0;
        _appCards.Clear();
        _appDict.Clear();
        ItemsPanel.Children.Clear();

        int index = 0;
        foreach (var app in _dataSource)
        {
            var card = new AppCard { AppInfo = app, Tag = index };
            card.AppClicked += (s, e) =>
            {
                if (s is AppCard c && c.Tag is int idx)
                {
                    _selectedIndex = idx;
                    RefreshSelectedState();
                    RaiseAppSelected();
                }
            };
            _appCards.Add(card);
            _appDict[index] = app;
            ItemsPanel.Children.Add(card);
            index++;
        }
        RefreshSelectedState();
    }

    private void RaiseAppSelected()
    {
        AppInfo? app = _appDict.ContainsKey(_selectedIndex) ? _appDict[_selectedIndex] : null;
        OnAppInfoSelected?.Invoke(this, app);
    }

    private void RefreshSelectedState()
    {
        for (int i = 0; i < _appCards.Count; i++)
        {
            _appCards[i].IsSelected = (i == _selectedIndex);
        }
        if (_selectedIndex < _appCards.Count)
            _appCards[_selectedIndex].BringIntoView();
    }
}

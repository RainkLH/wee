using System.Windows;
using System.Windows.Controls;

namespace wee.TodoList.Controls;

public partial class MonthDayPicker : UserControl
{
    public static readonly DependencyProperty SelectedDateProperty =
        DependencyProperty.Register(nameof(SelectedDate), typeof(DateTime), typeof(MonthDayPicker),
            new FrameworkPropertyMetadata(DateTime.Today, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault,
                OnSelectedDateChanged));

    private bool _suppressEvents;

    public DateTime SelectedDate
    {
        get => (DateTime)GetValue(SelectedDateProperty);
        set => SetValue(SelectedDateProperty, value);
    }

    public MonthDayPicker()
    {
        InitializeComponent();
        _suppressEvents = true;
        PopulateMonths();
        _suppressEvents = false;
        // 触发一次日期同步
        OnSelectedDateChanged(this, new DependencyPropertyChangedEventArgs(SelectedDateProperty, DateTime.Today, SelectedDate));
    }

    private void PopulateMonths()
    {
        var today = DateTime.Today;
        var now = new DateTime(today.Year, today.Month, 1);
        for (int i = 0; i < 7; i++)
        {
            var d = now.AddMonths(i);
            var yearLabel = d.Year == today.Year ? "今年" : "明年";
            MonthCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{yearLabel} {d.Month}月",
                Tag = new DateTime(d.Year, d.Month, 1)
            });
        }
    }

    private void PopulateDays(int year, int month)
    {
        DayCombo.Items.Clear();
        var daysInMonth = DateTime.DaysInMonth(year, month);
        for (int day = 1; day <= daysInMonth; day++)
        {
            DayCombo.Items.Add(new ComboBoxItem
            {
                Content = $"{day}日",
                Tag = day
            });
        }
    }

    private void SyncFromDate(DateTime date)
    {
        _suppressEvents = true;

        // 选中对应的月份
        var monthStart = new DateTime(date.Year, date.Month, 1);
        for (int i = 0; i < MonthCombo.Items.Count; i++)
        {
            if (MonthCombo.Items[i] is ComboBoxItem item && item.Tag is DateTime tag && tag == monthStart)
            {
                MonthCombo.SelectedIndex = i;
                break;
            }
        }

        // 重建该月的日期列表并选中
        PopulateDays(date.Year, date.Month);

        int day = date.Day;
        if (day > DayCombo.Items.Count)
            day = DayCombo.Items.Count;
        DayCombo.SelectedIndex = day - 1;

        _suppressEvents = false;
    }

    private static void OnSelectedDateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var picker = (MonthDayPicker)d;
        if (picker._suppressEvents) return;
        picker.SyncFromDate((DateTime)e.NewValue);
    }

    private void MonthCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        if (MonthCombo.SelectedItem is ComboBoxItem item && item.Tag is DateTime monthStart)
        {
            _suppressEvents = true;
            var oldDay = SelectedDate.Day;
            var daysInMonth = DateTime.DaysInMonth(monthStart.Year, monthStart.Month);
            var newDay = oldDay > daysInMonth ? daysInMonth : oldDay;
            SelectedDate = new DateTime(monthStart.Year, monthStart.Month, newDay);
            _suppressEvents = false;
            SyncFromDate(SelectedDate);
        }
    }

    private void DayCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressEvents) return;
        if (DayCombo.SelectedItem is ComboBoxItem item && item.Tag is int day)
        {
            SelectedDate = new DateTime(SelectedDate.Year, SelectedDate.Month, day);
        }
    }
}

using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using wee.TodoList.Models;

namespace wee.TodoList.Converters;

public class PriorityColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var priority = value switch
        {
            PriorityLevel p => p,
            int i => (PriorityLevel)i,
            _ => PriorityLevel.None
        };
        var isBackground = parameter is string s && s == "bg";

        var colorHex = priority switch
        {
            PriorityLevel.High => "#FF6B6B",
            PriorityLevel.Medium => "#FFA500",
            PriorityLevel.Low => "#4CC2FF",
            _ => "#888888"
        };

        if (isBackground)
            colorHex = priority switch
            {
                PriorityLevel.High => "#33FF6B6B",
                PriorityLevel.Medium => "#33FFA500",
                PriorityLevel.Low => "#334CC2FF",
                _ => "#22888888"
            };

        return new SolidColorBrush((Color)ColorConverter.ConvertFromString(colorHex));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return b ? Visibility.Visible : Visibility.Collapsed;
        return Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class BoolToVisibilityInverseConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b)
            return b ? Visibility.Collapsed : Visibility.Visible;
        return Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class TabActiveBgConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b && b)
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF3C3C3C"));
        return new SolidColorBrush(Colors.Transparent);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class TabInactiveBgConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is bool b && !b)
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#FF3C3C3C"));
        return new SolidColorBrush(Colors.Transparent);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class StringToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return string.IsNullOrEmpty(value as string) ? Visibility.Hidden : Visibility.Visible;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

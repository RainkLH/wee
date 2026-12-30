namespace wee.Memo.Services;

public static class MemoColors
{
    public static readonly Dictionary<string, ColorInfo> BuiltIn = new()
    {
        ["Yellow"] = new("#4A4A2D", "#FFD866", "黄色"),
        ["Green"] = new("#2D4A3A", "#66D89A", "绿色"),
        ["Blue"] = new("#2D3A4A", "#66B8FF", "蓝色"),
        ["Pink"] = new("#4A2D3A", "#FF66B8", "粉色"),
        ["Purple"] = new("#3A2D4A", "#B866FF", "紫色"),
        ["Gray"] = new("#3C3C3C", "#999999", "灰色"),
    };

    public static SolidColorBrush GetBarBrush(string colorName)
    {
        if (BuiltIn.TryGetValue(colorName, out var info))
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(info.BarBackground));
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#3C3C3C"));
    }

    public static SolidColorBrush GetAccentBrush(string colorName)
    {
        if (BuiltIn.TryGetValue(colorName, out var info))
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(info.AccentColor));
        return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#999999"));
    }

    public static Color GetAccentColor(string colorName)
    {
        if (BuiltIn.TryGetValue(colorName, out var info))
            return (Color)ColorConverter.ConvertFromString(info.AccentColor);
        return (Color)ColorConverter.ConvertFromString("#999999");
    }
}

public record ColorInfo(string BarBackground, string AccentColor, string Label);

namespace wee.TodoList.Services;

public class IconPositionData
{
    public double Left { get; set; }
    public double Top { get; set; }
}

public static class IconPositionService
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "wee", "widget_position.json");

    private const double DefaultOffsetRight = 60;
    private const double DefaultOffsetTop = 20;

    public static IconPositionData? Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                return JsonSerializer.Deserialize<IconPositionData>(json);
            }
        }
        catch { }
        return null;
    }

    public static void Save(double left, double top)
    {
        try
        {
            var data = new IconPositionData { Left = left, Top = top };
            var json = JsonSerializer.Serialize(data);
            File.WriteAllText(FilePath, json);
        }
        catch { }
    }

    public static IconPositionData GetDefaultPosition()
    {
        return new IconPositionData
        {
            Left = SystemParameters.WorkArea.Right - DefaultOffsetRight - 56,
            Top = SystemParameters.WorkArea.Top + DefaultOffsetTop
        };
    }
}

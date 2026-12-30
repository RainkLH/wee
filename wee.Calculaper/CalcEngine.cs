using Jace;

namespace wee.Calculaper;

public static class CalcEngine
{
    private static readonly CalculationEngine _engine = new();

    public static string Evaluate(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
            return "";

        try
        {
            var result = _engine.Calculate(expression);
            if (double.IsNaN(result))
                return "NaN";
            if (double.IsInfinity(result))
                return result > 0 ? "+∞" : "-∞";
            // Remove unnecessary trailing zeros
            if (result == Math.Floor(result) && !double.IsInfinity(result))
                return ((long)result).ToString();
            return result.ToString("G15");
        }
        catch
        {
            return "Incorrect";
        }
    }
}
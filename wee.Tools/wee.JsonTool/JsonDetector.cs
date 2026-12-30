using System.Text.RegularExpressions;

namespace wee.JsonTool;

public static class JsonDetector
{
    // Simple heuristic: starts with { or [ and the matching bracket count balances
    private static readonly Regex JsonPattern = new(
        @"^\s*(\{.*\}\s*$|\[.*\]\s*$)", RegexOptions.Compiled);

    public static bool IsJsonText(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return false;

        var trimmed = text.Trim();
        if (trimmed.Length < 2) return false;

        // Must start with { or [
        if (trimmed[0] != '{' && trimmed[0] != '[') return false;

        // Quick bracket balance check
        int braceCount = 0, bracketCount = 0;
        bool inString = false;
        bool escape = false;

        for (int i = 0; i < trimmed.Length; i++)
        {
            char c = trimmed[i];
            if (escape)
            {
                escape = false;
                continue;
            }
            if (c == '\\' && inString)
            {
                escape = true;
                continue;
            }
            if (c == '"' )
            {
                inString = !inString;
                continue;
            }
            if (inString) continue;

            if (c == '{') braceCount++;
            else if (c == '}') braceCount--;
            else if (c == '[') bracketCount++;
            else if (c == ']') bracketCount--;
        }

        return braceCount == 0 && bracketCount == 0;
    }
}
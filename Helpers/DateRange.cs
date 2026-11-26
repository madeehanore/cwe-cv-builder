using System.Globalization;

namespace CWE.Helpers;

public static class DateRange
{
    public static string Format(DateOnly? start, DateOnly? end, bool isCurrent = false)
    {
        var startText = start?.ToString("MMM yyyy", CultureInfo.InvariantCulture);
        var endText = isCurrent ? "Present" : end?.ToString("MMM yyyy", CultureInfo.InvariantCulture);

        if (startText is null && endText is null) return string.Empty;
        if (startText is null) return endText!;
        if (endText is null) return startText;
        return $"{startText} – {endText}";
    }

    public static string FormatSingle(DateOnly? date) =>
        date?.ToString("MMM yyyy", CultureInfo.InvariantCulture) ?? string.Empty;
}

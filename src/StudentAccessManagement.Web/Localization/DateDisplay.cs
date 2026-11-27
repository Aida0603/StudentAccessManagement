using System.Globalization;

namespace StudentAccessManagement.Web.Localization;

/// <summary>
/// Culture-aware date formatting. Timestamps are stored in UTC and shown in
/// the server's local time zone using the current UI culture.
/// </summary>
public static class DateDisplay
{
    private static DateTime ToLocal(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    private static string DatePattern(CultureInfo culture) => culture.TwoLetterISOLanguageName switch
    {
        "en" => "MMM d, yyyy",
        "kk" => "d MMMM yyyy 'ж.'",
        _ => "d MMMM yyyy 'г.'"
    };

    private static string TimePattern(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName == "en" ? "h:mm tt" : "HH:mm";

    public static string Date(DateTime utc)
    {
        var culture = CultureInfo.CurrentCulture;
        return ToLocal(utc).ToString(DatePattern(culture), culture);
    }

    public static string DateTimeText(DateTime utc)
    {
        var culture = CultureInfo.CurrentCulture;
        return ToLocal(utc).ToString($"{DatePattern(culture)}, {TimePattern(culture)}", culture);
    }

    /// <summary>Short day label for charts, e.g. "27.11" or "Nov 27".</summary>
    public static string ShortDay(DateOnly day)
    {
        var culture = CultureInfo.CurrentCulture;
        return day.ToString(culture.TwoLetterISOLanguageName == "en" ? "MMM d" : "dd.MM", culture);
    }

    /// <summary>ISO 8601 value for the HTML datetime attribute.</summary>
    public static string Iso(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);
}

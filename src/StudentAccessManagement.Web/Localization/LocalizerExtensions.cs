using System.Globalization;
using Microsoft.Extensions.Localization;
using StudentAccessManagement.Web.Constants;

namespace StudentAccessManagement.Web.Localization;

public static class LocalizerExtensions
{
    /// <summary>
    /// Picks the correct plural form. Every resource file defines three variants:
    /// "{key}.One", "{key}.Few" and "{key}.Many". Russian needs all three
    /// (1 студент, 2 студента, 5 студентов); English uses One/Many;
    /// Kazakh nouns do not change after numerals, so all three are equal.
    /// The value may contain {0} for the formatted number.
    /// </summary>
    public static string Plural(this IStringLocalizer localizer, string key, int count)
    {
        var form = GetPluralForm(count, CultureInfo.CurrentUICulture);
        return localizer[$"{key}.{form}", count.ToString("N0", CultureInfo.CurrentCulture)];
    }

    internal static string GetPluralForm(int count, CultureInfo culture)
    {
        var n = Math.Abs(count);
        switch (culture.TwoLetterISOLanguageName)
        {
            case "ru":
                if (n % 10 == 1 && n % 100 != 11) return "One";
                if (n % 10 is >= 2 and <= 4 && n % 100 is < 12 or > 14) return "Few";
                return "Many";
            case "en":
                return n == 1 ? "One" : "Many";
            default:
                return n == 1 ? "One" : "Many";
        }
    }

    /// <summary>Localized display label for a technical role name.</summary>
    public static string RoleLabel(this IStringLocalizer localizer, string? roleName) => roleName switch
    {
        RoleNames.Admin => localizer["Role.Admin"],
        RoleNames.Student => localizer["Role.Student"],
        _ => localizer["Role.None"]
    };
}

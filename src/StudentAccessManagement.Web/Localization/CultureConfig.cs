using System.Globalization;

namespace StudentAccessManagement.Web.Localization;

public static class CultureConfig
{
    public const string DefaultCulture = "kk-KZ";

    public static readonly IReadOnlyList<LanguageOption> Languages =
    [
        new("kk-KZ", "Қазақша", "ҚАЗ"),
        new("ru-RU", "Русский", "РУС"),
        new("en-US", "English", "ENG")
    ];

    public static readonly string[] SupportedCultures = Languages.Select(l => l.Culture).ToArray();

    public static bool IsSupported(string? culture) =>
        culture is not null && SupportedCultures.Contains(culture, StringComparer.OrdinalIgnoreCase);

    public static LanguageOption Current
    {
        get
        {
            var name = CultureInfo.CurrentUICulture.Name;
            return Languages.FirstOrDefault(l => l.Culture.Equals(name, StringComparison.OrdinalIgnoreCase))
                   ?? Languages[0];
        }
    }
}

public sealed record LanguageOption(string Culture, string NativeName, string ShortName)
{
    public string HtmlLang => Culture[..2];
}

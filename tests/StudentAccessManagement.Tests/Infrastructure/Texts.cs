using System.Globalization;
using System.Resources;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using AngleSharp.Html.Dom;
using AngleSharp.Html.Parser;

namespace StudentAccessManagement.Tests.Infrastructure;

/// <summary>Access to the application's translations, read from the compiled resources and the .resx sources.</summary>
public static class Texts
{
    public static readonly string[] Cultures = ["kk-KZ", "ru-RU", "en-US"];

    private static readonly ResourceManager Resources =
        new("StudentAccessManagement.Web.Resources.Localization.SharedResource", typeof(Program).Assembly);

    public static string Get(string key, string culture = "kk-KZ", params object[] args)
    {
        var value = Resources.GetString(key, new CultureInfo(culture))
                    ?? throw new KeyNotFoundException($"Resource '{key}' missing for {culture}");
        return args.Length == 0 ? value : string.Format(new CultureInfo(culture), value, args);
    }

    public static string RepositoryRoot
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "StudentAccessManagement.sln")))
            {
                dir = dir.Parent;
            }

            return dir?.FullName ?? throw new DirectoryNotFoundException("Repository root not found");
        }
    }

    public static string WebProjectDirectory => Path.Combine(RepositoryRoot, "src", "StudentAccessManagement.Web");

    /// <summary>key -> value for one culture, parsed from the .resx source file.</summary>
    public static IReadOnlyDictionary<string, string> LoadResx(string culture)
    {
        var path = Path.Combine(WebProjectDirectory, "Resources", "Localization", $"SharedResource.{culture}.resx");
        return XDocument.Load(path).Root!.Elements("data")
            .ToDictionary(d => (string)d.Attribute("name")!, d => (string?)d.Element("value") ?? string.Empty);
    }
}

/// <summary>Extracts every piece of user-visible text from a rendered page.</summary>
public static class PageText
{
    private static readonly HtmlParser Parser = new();
    private static readonly string[] TextAttributes = ["placeholder", "title", "aria-label", "alt", "data-label", "data-confirm-message"];

    public static IHtmlDocument Parse(string html) => Parser.ParseDocument(html);

    /// <summary>
    /// Visible text + translatable attributes + the JSON strings used by site.js.
    /// Excluded: language names (always shown in their own language), &lt;code&gt;
    /// (technical names such as the role "Student"). Test users get names that are not UI words.
    /// </summary>
    public static string Extract(string html)
    {
        var document = Parse(html);
        var parts = new List<string>();

        var i18n = document.QuerySelector("#app-i18n")?.TextContent;
        if (!string.IsNullOrWhiteSpace(i18n))
        {
            parts.AddRange(JsonSerializer.Deserialize<Dictionary<string, string>>(i18n)!.Values);
        }

        foreach (var element in document.QuerySelectorAll("script, style, code, svg, [data-culture]").ToList())
        {
            element.Remove();
        }

        parts.Add(document.Title ?? string.Empty);
        foreach (var element in document.All)
        {
            foreach (var attribute in TextAttributes)
            {
                var value = element.GetAttribute(attribute);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    parts.Add(value);
                }
            }

            // Client-side validation messages (data-val-required, data-val-email, ...), shown by jQuery Validation.
            // Parameters such as data-val-length-max or data-val-equalto-other are not text and are skipped.
            foreach (var attribute in element.Attributes.Where(a => System.Text.RegularExpressions.Regex.IsMatch(a.Name, "^data-val-[a-z]+$")))
            {
                parts.Add(attribute.Value);
            }
        }

        parts.Add(document.Body?.TextContent ?? string.Empty);
        return Regex.Replace(string.Join("\n", parts), @"[ \t ]+", " ");
    }
}

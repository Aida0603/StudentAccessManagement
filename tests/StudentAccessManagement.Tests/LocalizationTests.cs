using System.Globalization;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using StudentAccessManagement.Tests.Infrastructure;
using StudentAccessManagement.Web.Localization;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Resource files are complete and every key used by the code exists.</summary>
public class ResourceCompletenessTests
{
    [Fact(DisplayName = "kk-KZ, ru-RU and en-US resource files contain the same keys and no empty values")]
    public void ResourceFiles_AreComplete()
    {
        var kk = Texts.LoadResx("kk-KZ");
        var ru = Texts.LoadResx("ru-RU");
        var en = Texts.LoadResx("en-US");

        Assert.True(kk.Count > 300, $"Only {kk.Count} keys");
        Assert.Equal(kk.Keys.Order(), ru.Keys.Order());
        Assert.Equal(kk.Keys.Order(), en.Keys.Order());
        foreach (var (name, values) in new[] { ("kk", kk), ("ru", ru), ("en", en) })
        {
            Assert.All(values, pair => Assert.False(string.IsNullOrWhiteSpace(pair.Value), $"{name}: {pair.Key} is empty"));
        }

        // Format placeholders must match between languages, otherwise string.Format would fail or drop values.
        static string Placeholders(string value) => string.Join(",", Regex.Matches(value, @"\{\d+\}").Select(m => m.Value).Distinct().Order());
        foreach (var key in kk.Keys.Where(k => !k.StartsWith("Count.Users")))
        {
            Assert.True(Placeholders(kk[key]) == Placeholders(ru[key]) && Placeholders(kk[key]) == Placeholders(en[key]), $"Placeholder mismatch for {key}");
        }
    }

    [Fact(DisplayName = "Kazakh and Russian texts are really translated (not copies of English)")]
    public void Translations_DifferFromEnglish()
    {
        var kk = Texts.LoadResx("kk-KZ");
        var ru = Texts.LoadResx("ru-RU");
        var en = Texts.LoadResx("en-US");

        // Values that are legitimately identical in every language.
        var sameEverywhere = en.Where(p => p.Value.Contains('@') || !Regex.IsMatch(p.Value, "[A-Za-z]{3}")).Select(p => p.Key).ToHashSet();
        var untranslated = en.Keys.Where(k => !sameEverywhere.Contains(k) && (kk[k] == en[k] || ru[k] == en[k])).ToList();

        Assert.Empty(untranslated);
    }

    [Fact(DisplayName = "Every resource key referenced in views and C# code exists")]
    public void AllUsedKeys_Exist()
    {
        var keys = Texts.LoadResx("kk-KZ").Keys.ToHashSet();
        var used = new HashSet<string>();
        var source = Texts.WebProjectDirectory;

        foreach (var file in Directory.EnumerateFiles(source, "*.*", SearchOption.AllDirectories)
                     .Where(f => (f.EndsWith(".cshtml") || f.EndsWith(".cs")) && !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}")))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"\b(?:L|localizer|l)\[\s*""([A-Za-z0-9_.]+)""")) used.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, @"(?:ErrorMessage|Display\(Name|Prompt)\s*=\s*""([A-Z][A-Za-z]+\.[A-Za-z0-9.]+)""")) used.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, @"new\(""(Perm\.[A-Za-z]+)""")) used.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, @"""((?:Error|Students|Admin)\.[A-Za-z0-9]+\.[A-Za-z0-9.]+)""")) used.Add(m.Groups[1].Value);
            foreach (Match m in Regex.Matches(text, @"Plural\(\s*""([A-Za-z.]+)"""))
            {
                foreach (var form in new[] { "One", "Few", "Many" }) used.Add($"{m.Groups[1].Value}.{form}");
            }
        }

        // Keys built dynamically.
        foreach (var method in typeof(IdentityErrorDescriber).GetMethods(BindingFlags.Public | BindingFlags.Instance)
                     .Where(m => m.ReturnType == typeof(IdentityError)))
        {
            used.Add($"Identity.{method.Name}");
        }

        foreach (var page in new[] { "Register", "Login" })
        {
            used.Add($"{page}.AsideTitle");
            used.Add($"{page}.AsideText");
        }

        var missing = used.Where(k => !keys.Contains(k)).Order().ToList();
        Assert.True(used.Count > 250, $"Only {used.Count} keys found — the scanner is broken");
        Assert.Empty(missing);
    }

    [Theory(DisplayName = "Russian plural rules pick the right form")]
    [InlineData(1, "One")]
    [InlineData(2, "Few")]
    [InlineData(4, "Few")]
    [InlineData(5, "Many")]
    [InlineData(11, "Many")]
    [InlineData(12, "Many")]
    [InlineData(21, "One")]
    [InlineData(22, "Few")]
    [InlineData(111, "Many")]
    [InlineData(0, "Many")]
    public void RussianPlural(int count, string expected) =>
        Assert.Equal(expected, LocalizerExtensions.GetPluralForm(count, new CultureInfo("ru-RU")));

    [Theory(DisplayName = "English plural rules pick the right form")]
    [InlineData(1, "One")]
    [InlineData(0, "Many")]
    [InlineData(2, "Many")]
    public void EnglishPlural(int count, string expected) =>
        Assert.Equal(expected, LocalizerExtensions.GetPluralForm(count, new CultureInfo("en-US")));

    [Theory(DisplayName = "Plural texts read naturally in every language")]
    [InlineData("ru-RU", 1, "1 студент зарегистрирован")]
    [InlineData("ru-RU", 3, "3 студента зарегистрировано")]
    [InlineData("ru-RU", 25, "25 студентов зарегистрировано")]
    [InlineData("en-US", 1, "1 student registered")]
    [InlineData("en-US", 7, "7 students registered")]
    [InlineData("kk-KZ", 7, "7 студент тіркелген")]
    public void PluralTexts(string culture, int count, string expected)
    {
        var form = LocalizerExtensions.GetPluralForm(count, new CultureInfo(culture));
        Assert.Equal(expected, Texts.Get($"Count.StudentsRegistered.{form}", culture, count));
    }

    [Theory(DisplayName = "Dates are formatted with localized month names")]
    [InlineData("kk-KZ", "ж.")]
    [InlineData("ru-RU", "г.")]
    [InlineData("en-US", ",")]
    public void Dates_AreLocalized(string culture, string marker)
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = new CultureInfo(culture);
            var text = DateDisplay.Date(new DateTime(2026, 3, 15, 12, 0, 0, DateTimeKind.Utc));
            var month = CultureInfo.CurrentCulture.DateTimeFormat;
            Assert.Contains("2026", text);
            Assert.Contains(marker, text);
            Assert.True(text.Contains(month.GetMonthName(3), StringComparison.OrdinalIgnoreCase)
                        || text.Contains(month.MonthGenitiveNames[2], StringComparison.OrdinalIgnoreCase)
                        || text.Contains(month.GetAbbreviatedMonthName(3), StringComparison.OrdinalIgnoreCase), text);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}

/// <summary>Scenario 34 (HTTP part): language switching and a full audit of rendered pages in all three languages.</summary>
public class LocalizationTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    [Theory(DisplayName = "Client-side validation messages (data-val-*) are rendered in the page language")]
    [InlineData("kk-KZ")]
    [InlineData("ru-RU")]
    [InlineData("en-US")]
    public async Task ClientValidationMessages_AreLocalized(string culture)
    {
        var document = PageText.Parse(await factory.CreateBrowserClient().GetHtmlAsync($"/Account/Register?culture={culture}"));
        var required = document.QuerySelector("#Email")!.GetAttribute("data-val-required");
        Assert.Equal(Texts.Get("Validation.Required", culture, Texts.Get("Field.Email", culture)), required);
        Assert.Equal(Texts.Get("Validation.Email", culture), document.QuerySelector("#Email")!.GetAttribute("data-val-email"));
        Assert.Equal(Texts.Get("Validation.PasswordsDoNotMatch", culture), document.QuerySelector("#ConfirmPassword")!.GetAttribute("data-val-equalto"));
    }

    [Fact(DisplayName = "Kazakh is the default language")]
    public async Task DefaultLanguage_IsKazakh()
    {
        var html = await factory.CreateBrowserClient().GetHtmlAsync("/");
        var document = PageText.Parse(html);

        Assert.Equal("kk", document.DocumentElement.GetAttribute("lang"));
        Assert.Contains(Texts.Get("Home.Headline", "kk-KZ"), html);
    }

    [Fact(DisplayName = "34 Switching language sets the cookie and returns to the same local page")]
    public async Task SwitchLanguage_PersistsAndReturns()
    {
        var client = factory.CreateBrowserClient();

        var response = await client.PostFormAsync("/Settings/SetLanguage",
            new { culture = "ru-RU", returnUrl = "/Account/Login?ReturnUrl=%2FStudents" }, tokenPage: "/");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Account/Login?ReturnUrl=%2FStudents", response.LocationPath());
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith(".AspNetCore.Culture="));
        Assert.Contains("ru-RU", Uri.UnescapeDataString(cookie));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);

        var login = PageText.Parse(await client.GetHtmlAsync("/Account/Login?ReturnUrl=%2FStudents"));
        Assert.Equal("ru", login.DocumentElement.GetAttribute("lang"));
        Assert.Contains(Texts.Get("Login.Title", "ru-RU"), login.Title);

        // The choice persists for other pages.
        var home = PageText.Parse(await client.GetHtmlAsync("/"));
        Assert.Contains(Texts.Get("Home.Headline", "ru-RU"), home.Body!.TextContent);

        // And can be switched again.
        await client.PostFormAsync("/Settings/SetLanguage", new { culture = "en-US", returnUrl = "/" }, tokenPage: "/");
        Assert.Contains(Texts.Get("Home.Headline", "en-US"), await client.GetHtmlAsync("/"));
    }

    [Fact(DisplayName = "Language switch ignores external return URLs and unknown cultures")]
    public async Task SwitchLanguage_IsSafe()
    {
        var client = factory.CreateBrowserClient();

        var response = await client.PostFormAsync("/Settings/SetLanguage", new { culture = "xx-XX", returnUrl = "https://evil.example" }, tokenPage: "/");

        Assert.Equal("/", response.LocationPath());
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith(".AspNetCore.Culture=")));
    }
}

/// <summary>
/// Renders every main page as Guest, Student and Admin in kk-KZ, ru-RU and en-US and checks that:
/// no resource key is shown raw, no English UI text leaks into Kazakh/Russian pages,
/// and English pages contain no Cyrillic UI text.
/// </summary>
public sealed class LocalizationAuditFixture : IAsyncLifetime
{
    public TestWebApplicationFactory Factory { get; } = new();
    public string StudentEmail { get; } = UniqueEmail("audit");
    public string OtherStudentId { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        // Latin names that are not English UI words, so the English-leak check cannot confuse data with UI text.
        await Factory.CreateUserAsync(StudentEmail, StrongPassword, TestRoles.Student, "Zarina", "Bekova");
        for (var i = 0; i < 11; i++)
        {
            var user = await Factory.CreateUserAsync(UniqueEmail("audit"), StrongPassword, TestRoles.Student, $"Miras{i}", "Zhanibekov");
            OtherStudentId = user.Id;
        }
    }

    public Task DisposeAsync()
    {
        Factory.Dispose();
        return Task.CompletedTask;
    }
}

public class LocalizationAuditTests(LocalizationAuditFixture fixture) : IClassFixture<LocalizationAuditFixture>
{
    private static readonly Regex Cyrillic = new(@"\p{IsCyrillic}");

    public static TheoryData<string> Cultures => new() { "kk-KZ", "ru-RU", "en-US" };

    private async Task<HttpClient> ClientAsync(string culture, string? email = null, string? password = null)
    {
        var client = fixture.Factory.CreateBrowserClient();
        await client.PostFormAsync("/Settings/SetLanguage", new { culture, returnUrl = "/" }, tokenPage: "/");
        if (email is not null)
        {
            Assert.Equal(HttpStatusCode.Redirect, (await client.LoginAsync(email, password!)).StatusCode);
        }

        return client;
    }

    private static async Task<string> FetchAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        // Error pages (400/403/404/405/500) are audited too; only redirects would mean "nothing rendered".
        Assert.False((int)response.StatusCode is >= 300 and < 400, $"{url} redirected to {response.Headers.Location}");
        return await response.Content.ReadAsStringAsync();
    }

    private static void AssertFullyLocalized(string culture, string page, string html)
    {
        var text = PageText.Extract(html);
        var kk = Texts.LoadResx("kk-KZ");
        var en = Texts.LoadResx("en-US");
        var ru = Texts.LoadResx("ru-RU");
        var problems = new List<string>();

        // 1. No raw resource keys (a missing translation is rendered as its key).
        foreach (var key in kk.Keys)
        {
            if (Regex.IsMatch(text, $@"(?<![\w.]){Regex.Escape(key)}(?![\w])"))
            {
                problems.Add($"raw key '{key}'");
            }
        }

        if (culture == "en-US")
        {
            // 2a. English pages must not contain Cyrillic UI text.
            foreach (var line in text.Split('\n').Where(l => Cyrillic.IsMatch(l)))
            {
                problems.Add($"Cyrillic text '{line.Trim()}'");
            }
        }
        else
        {
            // 2b. Kazakh/Russian pages must not contain English UI strings.
            var other = culture == "kk-KZ" ? kk : ru;
            foreach (var (key, english) in en)
            {
                if (english == other[key] || english.Length < 4)
                {
                    continue;
                }

                foreach (var fragment in Regex.Split(english, @"\{\d+\}").Select(f => f.Trim()).Where(f => f.Length >= 4))
                {
                    var isSingleWord = !fragment.Contains(' ');
                    if (isSingleWord && fragment.Length < 4) continue;
                    if (!isSingleWord && fragment.Length < 8) continue;
                    var pattern = isSingleWord ? $@"\b{Regex.Escape(fragment)}\b" : Regex.Escape(fragment);
                    if (Regex.IsMatch(text, pattern))
                    {
                        problems.Add($"English text '{fragment}' ({key})");
                    }
                }
            }
        }

        Assert.True(problems.Count == 0, $"[{culture}] {page}:\n  " + string.Join("\n  ", problems.Distinct()));
    }

    [Theory(DisplayName = "Guest pages are fully localized")]
    [MemberData(nameof(Cultures))]
    public async Task GuestPages(string culture)
    {
        var client = await ClientAsync(culture);
        foreach (var url in new[] { "/", "/Account/Login", "/Account/Register", "/Account/Login?ReturnUrl=%2FStudents", "/missing-page", "/Error/500", "/Error/400" })
        {
            AssertFullyLocalized(culture, url, await FetchAsync(client, url));
        }

        // Validation messages (server-side).
        var register = await client.PostFormAsync("/Account/Register", new { FirstName = "", LastName = "", Email = "bad", Password = "short", ConfirmPassword = "x" });
        AssertFullyLocalized(culture, "POST /Account/Register (invalid)", await register.Content.ReadAsStringAsync());

        var weak = await client.PostFormAsync("/Account/Register", new { FirstName = "Ab", LastName = "Cd", Email = UniqueEmail(), Password = "weakpassword", ConfirmPassword = "weakpassword" });
        AssertFullyLocalized(culture, "POST /Account/Register (Identity errors)", await weak.Content.ReadAsStringAsync());

        var login = await client.LoginAsync(UniqueEmail("nobody"), "Wrong#Pass1");
        AssertFullyLocalized(culture, "POST /Account/Login (invalid)", await login.Content.ReadAsStringAsync());
    }

    [Theory(DisplayName = "Student pages are fully localized")]
    [MemberData(nameof(Cultures))]
    public async Task StudentPages(string culture)
    {
        var client = await ClientAsync(culture, fixture.StudentEmail, StrongPassword);
        foreach (var url in new[]
                 {
                     "/Dashboard", "/Students", "/Students?page=2", "/Students?sort=joined_desc", "/Students?search=no-such-person",
                     "/Students?search=Zarina", $"/Students/Details/{fixture.OtherStudentId}", "/Profile", "/Profile/ChangePassword",
                     "/Account/AccessDenied?ReturnUrl=%2FAdmin", "/Account/Logout"
                 })
        {
            AssertFullyLocalized(culture, url, await FetchAsync(client, url));
        }

        var wrongCurrent = await client.PostFormAsync("/Profile/ChangePassword",
            new { CurrentPassword = "Wrong#Pass1", NewPassword = "x", ConfirmNewPassword = "y" });
        AssertFullyLocalized(culture, "POST /Profile/ChangePassword (invalid)", await wrongCurrent.Content.ReadAsStringAsync());

        var badCurrent = await client.PostFormAsync("/Profile/ChangePassword",
            new { CurrentPassword = "Wrong#Pass1", NewPassword = "Valid#Pass2026", ConfirmNewPassword = "Valid#Pass2026" });
        AssertFullyLocalized(culture, "POST /Profile/ChangePassword (wrong current)", await badCurrent.Content.ReadAsStringAsync());

        var invalidProfile = await client.PostFormAsync("/Profile/Edit", new { FirstName = "", LastName = "" }, tokenPage: "/Profile");
        AssertFullyLocalized(culture, "POST /Profile/Edit (invalid)", await invalidProfile.Content.ReadAsStringAsync());

        var profile = await client.PostFormAsync("/Profile/Edit", new { FirstName = "Zarina", LastName = "Bekova" }, tokenPage: "/Profile");
        Assert.Equal(HttpStatusCode.Redirect, profile.StatusCode);
        AssertFullyLocalized(culture, "/Profile (after save, toast)", await FetchAsync(client, "/Profile"));
    }

    [Theory(DisplayName = "Admin pages are fully localized")]
    [MemberData(nameof(Cultures))]
    public async Task AdminPages(string culture)
    {
        var client = await ClientAsync(culture, TestWebApplicationFactory.AdminEmail, TestWebApplicationFactory.AdminPassword);
        foreach (var url in new[] { "/Admin", "/Admin/Roles", "/Students", "/Students?page=2", $"/Students/Details/{fixture.OtherStudentId}", "/Profile" })
        {
            AssertFullyLocalized(culture, url, await FetchAsync(client, url));
        }

        // Toast after a refused deletion.
        var self = await fixture.Factory.FindUserByEmailAsync(TestWebApplicationFactory.AdminEmail);
        await client.PostFormAsync($"/Students/Delete/{self!.Id}", Array.Empty<KeyValuePair<string, string>>(), tokenPage: "/Students");
        AssertFullyLocalized(culture, "/Students (error toast)", await FetchAsync(client, "/Students"));
    }
}

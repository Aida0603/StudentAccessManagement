using System.Text.RegularExpressions;
using Microsoft.Playwright;
using StudentAccessManagement.E2ETests.Infrastructure;

namespace StudentAccessManagement.E2ETests;

[Collection(AppCollection.Name)]
public class ThemeAndLanguageTests(AppServerFixture app)
{
    private static Task<string?> ThemeAsync(IPage page) => page.GetAttributeAsync("html", "data-theme");

    [Fact(DisplayName = "35 The chosen theme is applied, stored and still active after a reload")]
    public async Task Theme_PersistsAfterReload()
    {
        await using var context = await app.NewContextAsync("light");
        var page = await context.NewPageAsync();
        var problems = page.TrackProblems();
        await page.GotoAsync("/");
        Assert.Equal("light", await ThemeAsync(page));
        Assert.Equal("rgb(245, 247, 242)", await page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor"));

        await page.ClickAsync("[data-theme-menu] > summary");
        await page.ClickAsync("[data-theme-choice=dark]");

        Assert.Equal("dark", await ThemeAsync(page));
        Assert.Equal("dark", await page.EvaluateAsync<string>("() => localStorage.getItem('sam-theme')"));
        Assert.Equal("true", await page.GetAttributeAsync("[data-theme-choice=dark]", "aria-pressed"));

        await page.ReloadAsync();
        Assert.Equal("dark", await ThemeAsync(page));
        Assert.Equal("dark", await page.GetAttributeAsync("html", "data-theme-pref"));
        Assert.Equal("rgb(16, 26, 22)", await page.EvaluateAsync<string>("() => getComputedStyle(document.body).backgroundColor"));

        await page.GotoAsync("/Account/Login");
        Assert.Equal("dark", await ThemeAsync(page));
        Assert.Empty(problems);
    }

    [Fact(DisplayName = "System theme follows the operating system setting live")]
    public async Task SystemTheme_FollowsOs()
    {
        await using var context = await app.NewContextAsync("system");
        var page = await context.NewPageAsync();
        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        await page.GotoAsync("/");
        Assert.Equal("dark", await ThemeAsync(page));

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Light });
        await page.WaitForFunctionAsync("() => document.documentElement.dataset.theme === 'light'");
        Assert.Equal("system", await page.GetAttributeAsync("html", "data-theme-pref"));

        await page.EmulateMediaAsync(new PageEmulateMediaOptions { ColorScheme = ColorScheme.Dark });
        await page.WaitForFunctionAsync("() => document.documentElement.dataset.theme === 'dark'");
    }

    [Fact(DisplayName = "The theme is applied before the stylesheet loads (no flash of the wrong theme)")]
    public async Task Theme_NoFlash()
    {
        await using var context = await app.NewContextAsync("dark");
        var page = await context.NewPageAsync();
        await context.AddInitScriptAsync(
            "document.addEventListener('readystatechange', () => { if (!window.__firstTheme) window.__firstTheme = document.documentElement.dataset.theme; }, { once: true });");
        await page.GotoAsync("/");

        var order = await page.EvaluateAsync<string[]>(
            "() => [...document.head.children].map(e => e.tagName + ':' + (e.getAttribute('src') || e.getAttribute('href') || ''))");
        var themeScript = Array.FindIndex(order, e => e.StartsWith("SCRIPT:") && e.Contains("theme-init.js"));
        var stylesheet = Array.FindIndex(order, e => e.StartsWith("LINK:") && e.Contains("site.css"));
        Assert.True(themeScript >= 0 && themeScript < stylesheet, string.Join(", ", order));
        Assert.False(await page.EvaluateAsync<bool>("() => { const s = document.querySelector('script[src*=\"theme-init\"]'); return s.async || s.defer; }"));
        Assert.Equal("dark", await page.EvaluateAsync<string>("() => window.__firstTheme"));
    }

    [Fact(DisplayName = "34 Switching the language in the UI keeps the page and persists the choice")]
    public async Task LanguageSwitch_InBrowser()
    {
        await using var context = await app.NewContextAsync("light", "kk-KZ");
        var page = await context.NewPageAsync();
        var problems = page.TrackProblems();
        await page.GotoAsync("/Account/Login?ReturnUrl=%2FStudents");
        Assert.Equal("Жүйеге кіру", (await page.TextContentAsync("h1"))!.Trim());
        Assert.Equal("kk", await page.GetAttributeAsync("html", "lang"));

        async Task SwitchAsync(string culture)
        {
            await page.ClickAsync("details[data-menu]:has([data-culture]) > summary");
            await page.ClickAsync($"[data-culture='{culture}']");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        }

        await SwitchAsync("ru-RU");
        Assert.EndsWith("/Account/Login?ReturnUrl=%2FStudents", page.Url);
        Assert.Equal("Вход в систему", (await page.TextContentAsync("h1"))!.Trim());
        Assert.Equal("ru", await page.GetAttributeAsync("html", "lang"));
        Assert.StartsWith("Вход в систему", await page.TitleAsync());

        await page.GotoAsync("/");
        Assert.Equal("ru", await page.GetAttributeAsync("html", "lang"));

        await SwitchAsync("en-US");
        Assert.Equal("Secure, role-based access for students", (await page.TextContentAsync("h1"))!.Trim());
        await page.ReloadAsync();
        Assert.Equal("en", await page.GetAttributeAsync("html", "lang"));

        var text = await page.InnerTextAsync("body");
        Assert.DoesNotMatch(new Regex(@"\b(Nav|Home|Students|Admin|Role|Common|Login|Register)\.[A-Z]\w+"), text);
        Assert.Empty(problems);
    }

    [Fact(DisplayName = "JavaScript messages are localized (theme toast, password toggle labels)")]
    public async Task JavaScriptMessages_AreLocalized()
    {
        await using var context = await app.NewContextAsync("light", "ru-RU");
        var page = await context.NewPageAsync();
        await page.GotoAsync("/Account/Register");

        await page.ClickAsync("#Password + [data-password-toggle]");
        Assert.Equal("Скрыть пароль", await page.GetAttributeAsync("#Password + [data-password-toggle]", "aria-label"));
        Assert.Equal("text", await page.GetAttributeAsync("#Password", "type"));

        await page.FillAsync("#Password", "weak");
        Assert.Equal("Слабый", (await page.TextContentAsync("[data-strength-label]"))!.Trim());
        await page.FillAsync("#Password", "Strong#2026");
        Assert.Equal("Надёжный", (await page.TextContentAsync("[data-strength-label]"))!.Trim());
        Assert.Equal(5, await page.Locator("#password-rules li.is-met").CountAsync());

        await page.ClickAsync("[data-theme-menu] > summary");
        await page.ClickAsync("[data-theme-choice=dark]");
        Assert.Equal("Тема изменена: Тёмная", (await page.Locator(".toast-message").Last.TextContentAsync())!.Trim());
    }
}

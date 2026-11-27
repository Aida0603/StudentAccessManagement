using Microsoft.Playwright;
using StudentAccessManagement.E2ETests.Infrastructure;

namespace StudentAccessManagement.E2ETests;

/// <summary>Every link, menu and button on the main pages really works, for every role.</summary>
[Collection(AppCollection.Name)]
public class InteractionTests(AppServerFixture app)
{
    private static readonly string[] Cultures = ["kk-KZ", "ru-RU", "en-US"];

    private async Task<(IBrowserContext Context, IPage Page, string[] Urls)> SessionAsync(string role)
    {
        var context = await app.NewContextAsync("light", "kk-KZ", 1366, 900);
        var page = await context.NewPageAsync();
        switch (role)
        {
            case "student":
            {
                var email = await app.RegisterStudentAsync("Asel", "Mukanova");
                var otherEmail = await app.RegisterStudentAsync("Miras", "Zhanibekov");
                await page.LoginAsync(email, AppServerFixture.StudentPassword);
                var otherId = await OtherStudentIdAsync(page, "Zhanibekov");
                return (context, page, ["/Dashboard", "/Students", $"/Students/Details/{otherId}", "/Profile", "/Profile/ChangePassword", "/Account/AccessDenied?ReturnUrl=%2FAdmin", "/"]);
            }
            case "admin":
            {
                await app.RegisterStudentAsync("Kamila", "Yesenova");
                await page.LoginAsync(AppServerFixture.AdminEmail, app.AdminPassword);
                var otherId = await OtherStudentIdAsync(page, "Yesenova");
                return (context, page, ["/Admin", "/Admin/Roles", "/Students", $"/Students/Details/{otherId}", "/Profile", "/Profile/ChangePassword", "/"]);
            }
            default:
                return (context, page, ["/", "/Account/Login", "/Account/Register", "/Account/Login?ReturnUrl=%2FStudents", "/missing-page"]);
        }
    }

    private static async Task<string> OtherStudentIdAsync(IPage page, string lastName)
    {
        await page.GotoAsync($"/Students?search={lastName}");
        return (await page.GetAttributeAsync("tbody tr[data-student-id]", "data-student-id"))!;
    }

    [Theory(DisplayName = "Every link, menu, language and theme button works on every main page")]
    [InlineData("guest")]
    [InlineData("student")]
    [InlineData("admin")]
    public async Task LinksAndButtons(string role)
    {
        var (context, page, urls) = await SessionAsync(role);
        await using var _ = context;
        var problems = page.TrackProblems("/missing-page", "/Account/AccessDenied");
        var failures = new List<string>();
        var checkedLinks = new HashSet<string>();

        foreach (var url in urls)
        {
            await page.GotoAsync(url);

            // 1. Every link answers with a page (redirects followed, then 200).
            var hrefs = await page.EvaluateAsync<string[]>("() => [...document.querySelectorAll('a[href]')].map(a => a.getAttribute('href'))");
            foreach (var href in hrefs.Distinct())
            {
                if (href.StartsWith('#')) continue;
                if (!href.StartsWith('/')) { failures.Add($"{role} {url}: non-local link {href}"); continue; }
                if (!checkedLinks.Add(href)) continue;
                var response = await context.APIRequest.GetAsync(href);
                if (response.Status != 200) failures.Add($"{role} {url}: link {href} → {response.Status}");
            }

            // 2. Every dropdown menu opens and closes.
            var menus = page.Locator("details[data-menu] > summary");
            for (var i = 0; i < await menus.CountAsync(); i++)
            {
                await menus.Nth(i).ClickAsync();
                if (!await page.Locator("details[data-menu][open] .menu-panel").IsVisibleAsync()) failures.Add($"{role} {url}: menu #{i} did not open");
                await page.Keyboard.PressAsync("Escape");
                if (await page.Locator("details[data-menu][open]").CountAsync() > 0) failures.Add($"{role} {url}: menu #{i} did not close");
            }

            // 3. Every language button returns to the same page in the chosen language.
            var expectedPath = new Uri(page.Url).PathAndQuery;
            foreach (var culture in Cultures)
            {
                await page.ClickAsync("details[data-menu]:has([data-culture]) > summary");
                await page.RunAndWaitForResponseAsync(
                    () => page.ClickAsync($"[data-culture='{culture}']"),
                    r => r.Request.IsNavigationRequest && r.Request.Method == "GET");
                await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
                if (new Uri(page.Url).PathAndQuery != expectedPath) failures.Add($"{role} {url}: language {culture} went to {page.Url}");
                if (await page.GetAttributeAsync("html", "lang") != culture[..2]) failures.Add($"{role} {url}: lang is not {culture}");
            }

            // 4. Theme buttons.
            foreach (var theme in new[] { "dark", "light" })
            {
                await page.ClickAsync("[data-theme-menu] > summary");
                await page.ClickAsync($"[data-theme-choice={theme}]");
                if (await page.GetAttributeAsync("html", "data-theme") != theme) failures.Add($"{role} {url}: theme {theme} not applied");
            }

            // 5. Password visibility toggles.
            var toggles = page.Locator("[data-password-toggle]");
            for (var i = 0; i < await toggles.CountAsync(); i++)
            {
                var input = toggles.Nth(i).Locator("xpath=preceding-sibling::input");
                await toggles.Nth(i).ClickAsync();
                if (await input.GetAttributeAsync("type") != "text") failures.Add($"{role} {url}: password toggle #{i} did not show the password");
                await toggles.Nth(i).ClickAsync();
                if (await input.GetAttributeAsync("type") != "password") failures.Add($"{role} {url}: password toggle #{i} did not hide the password");
            }

            // 6. Sidebar toggle (signed-in pages) and toast close buttons.
            if (await page.Locator("[data-sidebar-toggle]").CountAsync() > 0)
            {
                await page.ClickAsync("[data-sidebar-toggle]");
                if (await page.GetAttributeAsync("html", "data-sidebar") != "collapsed") failures.Add($"{role} {url}: sidebar did not collapse");
                await page.ClickAsync("[data-sidebar-toggle]");
                if (await page.GetAttributeAsync("html", "data-sidebar") is not null) failures.Add($"{role} {url}: sidebar did not expand");
            }

            var closes = page.Locator("[data-toast-close]");
            while (await closes.CountAsync() > 0)
            {
                await closes.First.ClickAsync();
                await page.WaitForTimeoutAsync(300);
            }
        }

        failures.AddRange(problems);
        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }

    [Fact(DisplayName = "Client-side validation shows localized messages without sending the form")]
    public async Task ClientSideValidation()
    {
        await using var context = await app.NewContextAsync("light", "ru-RU");
        var page = await context.NewPageAsync();
        await page.GotoAsync("/Account/Register");
        var posts = 0;
        page.Request += (_, request) => { if (request.Method == "POST") posts++; };

        await page.ClickAsync("[data-testid=register-form] button[type=submit]");
        await page.WaitForTimeoutAsync(300);

        Assert.EndsWith("/Account/Register", page.Url);
        Assert.Equal(0, posts);
        Assert.Equal("Поле «Имя» обязательно для заполнения.", (await page.TextContentAsync("[data-valmsg-for=FirstName]"))!.Trim());
        Assert.Equal(5, await page.Locator(".field-validation-error").CountAsync());

        await page.FillAsync("#Email", "not-an-email");
        await page.FillAsync("#Password", "Student#2026");
        await page.FillAsync("#ConfirmPassword", "Different#2026");
        await page.ClickAsync("[data-testid=register-form] button[type=submit]");
        Assert.Equal("Введите корректный адрес электронной почты.", (await page.TextContentAsync("[data-valmsg-for=Email]"))!.Trim());
        Assert.Equal("Пароли не совпадают.", (await page.TextContentAsync("[data-valmsg-for=ConfirmPassword]"))!.Trim());
        Assert.Equal("true", await page.GetAttributeAsync("#Email", "aria-invalid"));
        Assert.Equal(0, posts);
    }

    [Fact(DisplayName = "Guests on a phone can reach Login from the top bar")]
    public async Task MobileGuestLogin()
    {
        await using var context = await app.NewContextAsync("light", "kk-KZ", 390, 844);
        var page = await context.NewPageAsync();
        await page.GotoAsync("/missing-page");

        var login = page.Locator(".topbar a.topbar-login");
        Assert.True(await login.IsVisibleAsync());
        Assert.Equal("Кіру", await login.GetAttributeAsync("aria-label"));
        await login.ClickAsync();
        await page.WaitForURLAsync("**/Account/Login");
        Assert.Equal(0, await page.HorizontalOverflowAsync());
    }
}

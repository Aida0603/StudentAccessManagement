using System.Text.RegularExpressions;
using Microsoft.Playwright;
using StudentAccessManagement.E2ETests.Infrastructure;

namespace StudentAccessManagement.E2ETests;

/// <summary>
/// Opens every main page in real Chromium for Guest, Student and Admin, in both themes,
/// all three languages and four screen sizes, and checks for horizontal overflow,
/// console errors, failed requests and untranslated resource keys.
/// </summary>
[Collection(AppCollection.Name)]
public class VisualAuditTests(AppServerFixture app)
{
    private static readonly Regex RawKey = new(@"\b(Nav|Home|Students|Admin|Role|Roles|Common|Login|Register|Dashboard|Profile|Perm|Field|Validation|Password|Error|Toast|Theme|Pagination|Identity|Count|A11y)\.[A-Z]\w+");

    public static TheoryData<int, int, string> Viewports => new()
    {
        { 1920, 1080, "light" }, { 1920, 1080, "dark" },
        { 1366, 768, "light" }, { 1366, 768, "dark" },
        { 768, 1024, "light" }, { 768, 1024, "dark" },
        { 390, 844, "light" }, { 390, 844, "dark" }
    };

    [Theory(DisplayName = "Main pages: no overflow, console errors, failed requests or raw keys")]
    [MemberData(nameof(Viewports))]
    public async Task MainPages(int width, int height, string theme)
    {
        var studentEmail = await app.RegisterStudentAsync("Aliya", "Nurgali");
        await app.RegisterStudentAsync("Olzhas", "Tulegenov");
        var failures = new List<string>();

        foreach (var culture in new[] { "kk-KZ", "ru-RU", "en-US" })
        {
            foreach (var (role, pages) in new[]
                     {
                         ("guest", new[] { "/", "/Account/Login", "/Account/Register", "/Account/Login?ReturnUrl=%2FStudents", "/not-found-page" }),
                         ("student", new[] { "/Dashboard", "/Students", "/Profile", "/Profile/ChangePassword", "/Account/AccessDenied?ReturnUrl=%2FAdmin" }),
                         ("admin", new[] { "/Admin", "/Students", "/Admin/Roles", "/Profile" })
                     })
            {
                await using var context = await app.NewContextAsync(theme, culture, width, height);
                var page = await context.NewPageAsync();
                var problems = page.TrackProblems("/not-found-page", "/Account/AccessDenied");
                if (role == "student") await page.LoginAsync(studentEmail, AppServerFixture.StudentPassword);
                if (role == "admin") await page.LoginAsync(AppServerFixture.AdminEmail, app.AdminPassword);

                foreach (var url in pages)
                {
                    await page.GotoAsync(url, new PageGotoOptions { WaitUntil = WaitUntilState.NetworkIdle });
                    var label = $"{width}x{height} {theme} {culture} {role} {url}";

                    Assert.Equal(theme, await page.GetAttributeAsync("html", "data-theme"));
                    var overflow = await page.HorizontalOverflowAsync();
                    if (overflow > 0) failures.Add($"{label}: {overflow}px horizontal overflow ({await page.OverflowCulpritsAsync()})");

                    var text = await page.InnerTextAsync("body");
                    var key = RawKey.Match(text);
                    if (key.Success) failures.Add($"{label}: raw resource key '{key.Value}'");
                }

                failures.AddRange(problems.Select(p => $"{width}x{height} {theme} {culture} {role}: {p}"));
            }
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures));
    }
}

/// <summary>Measures rendered text contrast (WCAG AA) in Light and Dark mode, including hover and open states.</summary>
[Collection(AppCollection.Name)]
public class ContrastTests(AppServerFixture app)
{
    private static async Task AuditAsync(IPage page, string label, List<string> failures, string scope = "body")
    {
        foreach (var issue in await page.ContrastIssuesAsync(scope))
        {
            failures.Add($"{label}: {issue}");
        }
    }

    /// <summary>
    /// Hovers EVERY visible interactive element on the page and measures its contrast in the hover state,
    /// then tabs through the page and checks that each focused element has a visible outline and readable text.
    /// </summary>
    private static async Task AuditHoverAsync(IPage page, string label, List<string> failures)
    {
        var targets = page.Locator("main a, main button, main summary, .topbar a, .topbar summary, .topbar button, .sidebar a")
            .Filter(new LocatorFilterOptions { Visible = true });
        var count = await targets.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var target = targets.Nth(i);
            if (await target.EvaluateAsync<bool>("e => e.disabled || e.getAttribute('aria-disabled') === 'true'")) continue;
            await target.HoverAsync(new LocatorHoverOptions { Force = true });
            await page.WaitForTimeoutAsync(180); // colour transitions take 160 ms
            await target.EvaluateAsync("e => e.setAttribute('data-audit', '')");
            await AuditAsync(page, $"{label} hover #{i}", failures, "[data-audit]");
            await target.EvaluateAsync("e => e.removeAttribute('data-audit')");
        }

        await page.Mouse.MoveAsync(0, 0);
        await page.EvaluateAsync("() => document.activeElement && document.activeElement.blur()");
        for (var i = 0; i < 30; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            var focus = await page.EvaluateAsync<string>("""
                () => { const e = document.activeElement; if (!e || e === document.body) return 'none';
                        const s = getComputedStyle(e); e.setAttribute('data-audit', '');
                        return (s.outlineStyle !== 'none' && parseFloat(s.outlineWidth) > 0) || s.boxShadow !== 'none' ? 'ok' : 'no-outline:' + e.outerHTML.slice(0, 80); }
                """);
            if (focus == "none") break;
            if (focus.StartsWith("no-outline")) failures.Add($"{label} focus #{i}: {focus}");
            await AuditAsync(page, $"{label} focus #{i}", failures, "[data-audit]");
            await page.EvaluateAsync("() => document.querySelectorAll('[data-audit]').forEach(e => e.removeAttribute('data-audit'))");
        }
    }

    [Theory(DisplayName = "All visible text meets WCAG AA contrast, including hover, menus, dialog, toasts and validation")]
    [InlineData("light")]
    [InlineData("dark")]
    public async Task TextContrast(string theme)
    {
        var failures = new List<string>();
        var studentEmail = await app.RegisterStudentAsync("Saule", "Karimova");

        // Guest pages, including validation errors.
        await using (var context = await app.NewContextAsync(theme, "en-US", 1366, 900))
        {
            var page = await context.NewPageAsync();
            foreach (var url in new[] { "/", "/Account/Login", "/Account/Register", "/missing", "/Account/Login?ReturnUrl=%2FStudents" })
            {
                await page.GotoAsync(url);
                await AuditAsync(page, $"{theme} guest {url}", failures);
                await AuditHoverAsync(page, $"{theme} guest {url}", failures);
            }

            await page.GotoAsync("/Account/Register");
            await page.FillAsync("#Email", studentEmail); // duplicate → server-side error
            await page.FillAsync("#Password", "password");
            await page.FillAsync("#ConfirmPassword", "password");
            await page.ClickAsync("[data-testid=register-form] button[type=submit]");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            Assert.True(await page.Locator(".field-validation-error").CountAsync() > 0);
            await AuditAsync(page, $"{theme} register validation", failures);

            await page.GotoAsync("/Account/Login");
            await page.FillAsync("#Email", "nobody@example.com");
            await page.FillAsync("#Password", "Wrong#Pass1");
            await page.ClickAsync("[data-testid=login-form] button[type=submit]");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            await AuditAsync(page, $"{theme} login error", failures);
        }

        // Student pages.
        await using (var context = await app.NewContextAsync(theme, "en-US", 1366, 900))
        {
            var page = await context.NewPageAsync();
            await page.LoginAsync(studentEmail, AppServerFixture.StudentPassword);
            foreach (var url in new[] { "/Dashboard", "/Students", "/Profile", "/Profile/ChangePassword", "/Account/AccessDenied?ReturnUrl=%2FAdmin" })
            {
                await page.GotoAsync(url);
                await AuditAsync(page, $"{theme} student {url}", failures);
                await AuditHoverAsync(page, $"{theme} student {url}", failures);
            }

            // Success toast after saving the profile (server-side TempData toast).
            await page.GotoAsync("/Profile");
            await page.ClickAsync("[data-testid=profile-form] button[type=submit]");
            await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
            Assert.True(await page.Locator(".toast-success").IsVisibleAsync());
            await AuditAsync(page, $"{theme} success toast", failures, ".toast-region");
        }

        // Admin pages, menus, dialog and toasts.
        await using (var context = await app.NewContextAsync(theme, "en-US", 1366, 900))
        {
            var page = await context.NewPageAsync();
            await page.LoginAsync(AppServerFixture.AdminEmail, app.AdminPassword);
            foreach (var url in new[] { "/Admin", "/Students", "/Admin/Roles" })
            {
                await page.GotoAsync(url);
                await AuditAsync(page, $"{theme} admin {url}", failures);
                await AuditHoverAsync(page, $"{theme} admin {url}", failures);
            }

            await page.GotoAsync("/Students");
            foreach (var menu in new[] { "details[data-menu]:has([data-culture]) > summary", "[data-theme-menu] > summary", "summary.user-chip" })
            {
                await page.ClickAsync(menu);
                await AuditAsync(page, $"{theme} open menu {menu}", failures, "details[open] .menu-panel");
                var item = page.Locator("details[open] .menu-item").First;
                await item.HoverAsync();
                await page.WaitForTimeoutAsync(200);
                await AuditAsync(page, $"{theme} hovered menu item {menu}", failures, "details[open] .menu-panel");
                await page.Keyboard.PressAsync("Escape");
            }

            await page.Locator("[data-testid=delete-student]").First.ClickAsync();
            await page.Locator("#confirm-dialog").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
            await AuditAsync(page, $"{theme} dialog", failures, "#confirm-dialog");
            await page.HoverAsync("[data-dialog-confirm]");
            await page.WaitForTimeoutAsync(220);
            await AuditAsync(page, $"{theme} dialog hover danger", failures, "#confirm-dialog");
            await page.ClickAsync("[data-dialog-cancel]");

            // Toasts: info (theme change, generated by JavaScript) and error.
            await page.ClickAsync("[data-theme-menu] > summary");
            await page.ClickAsync($"[data-theme-choice={theme}]");
            await page.EvaluateAsync("() => window.StudentAccess.toast('Error toast contrast check', 'error')");
            await AuditAsync(page, $"{theme} info and error toasts", failures, ".toast-region");
        }

        Assert.True(failures.Count == 0, string.Join("\n", failures.Distinct()));
    }
}

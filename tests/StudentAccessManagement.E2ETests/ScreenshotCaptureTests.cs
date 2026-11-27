using Microsoft.Playwright;
using StudentAccessManagement.E2ETests.Infrastructure;

namespace StudentAccessManagement.E2ETests;

/// <summary>Runs only when SAM_CAPTURE_SCREENSHOTS=1 is set (regenerates docs/screenshots).</summary>
public sealed class ScreenshotFactAttribute : FactAttribute
{
    public ScreenshotFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("SAM_CAPTURE_SCREENSHOTS") != "1")
        {
            Skip = "Set SAM_CAPTURE_SCREENSHOTS=1 to regenerate docs/screenshots.";
        }
    }
}

[CollectionDefinition(Name)]
public class ScreenshotCollection : ICollectionFixture<AppServerFixture>
{
    public const string Name = "Screenshot server (separate clean database)";
}

/// <summary>
/// Captures the 20 evidence screenshots from the running application with fictional demo users.
/// Every screenshot is preceded by assertions, so a screenshot is only written when the
/// scenario it documents really happened.
/// </summary>
[Collection(ScreenshotCollection.Name)]
public class ScreenshotCaptureTests(AppServerFixture app)
{
    private static readonly string Folder = Path.Combine(AppServerFixture.RepositoryRoot, "docs", "screenshots");

    private const string StudentEmail = "aigerim.seitkali@example.com";

    private static readonly (string First, string Last, string Email)[] DemoStudents =
    [
        ("Нұрлан", "Әбенов", "nurlan.abenov@example.com"), ("Дина", "Жұмабаева", "dina.zhumabayeva@example.com"),
        ("Ерлан", "Сапаров", "erlan.saparov@example.com"), ("Мадина", "Төлеуова", "madina.toleuova@example.com"),
        ("Тимур", "Қасымов", "timur.kassymov@example.com"), ("Әлия", "Нұрғалиева", "aliya.nurgaliyeva@example.com"),
        ("Санжар", "Омаров", "sanzhar.omarov@example.com"), ("Жанар", "Беккали", "zhanar.bekkali@example.com"),
        ("Арман", "Исаев", "arman.isayev@example.com"), ("Гүлназ", "Мұратова", "gulnaz.muratova@example.com"),
        ("Данияр", "Ахметов", "daniyar.akhmetov@example.com")
    ];

    private static async Task ShotAsync(IPage page, string name, bool fullPage = false)
    {
        Directory.CreateDirectory(Folder);
        await page.WaitForTimeoutAsync(450); // let toasts/dialogs finish their entrance animation
        var viewport = page.ViewportSize!;
        if (fullPage)
        {
            // Grow the viewport to the whole document instead of stitching, so the fixed
            // sidebar spans the full height exactly as a tall browser window would show it.
            var height = await page.EvaluateAsync<int>("() => Math.ceil(document.documentElement.scrollHeight)");
            await page.SetViewportSizeAsync(viewport.Width, Math.Max(height, viewport.Height));
            await page.WaitForTimeoutAsync(250);
        }

        await page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(Folder, name),
            Animations = ScreenshotAnimations.Disabled,
            Caret = ScreenshotCaret.Hide
        });

        if (fullPage)
        {
            await page.SetViewportSizeAsync(viewport.Width, viewport.Height);
        }
    }

    [ScreenshotFact(DisplayName = "Capture the 20 documentation screenshots")]
    public async Task CaptureAll()
    {
        foreach (var (first, last, email) in DemoStudents)
        {
            await app.RegisterStudentAsync(first, last, email);
        }

        // ---------------------------------------------------------------- Guest
        await using var guest = await app.NewContextAsync("light", "kk-KZ", 1440, 900);
        var page = await guest.NewPageAsync();

        await page.GotoAsync("/");
        Assert.True(await page.Locator("a[href='/Account/Register']").First.IsVisibleAsync());
        await ShotAsync(page, "01-home-light.png", fullPage: true);

        await page.GotoAsync("/Account/Register");
        await page.FillAsync("#FirstName", "Айгерім");
        await page.FillAsync("#LastName", "Сейітқали");
        await page.FillAsync("#Email", StudentEmail);
        await page.FillAsync("#Password", AppServerFixture.StudentPassword);
        await page.FillAsync("#ConfirmPassword", AppServerFixture.StudentPassword);
        Assert.Equal("password", await page.GetAttributeAsync("#Password", "type")); // masked
        Assert.Equal(5, await page.Locator("#password-rules li.is-met").CountAsync());
        await ShotAsync(page, "02-register.png");

        // Server-side validation: duplicate e-mail and a weak password (passes the client-side length check).
        var invalid = await guest.NewPageAsync();
        await invalid.GotoAsync("/Account/Register");
        await invalid.FillAsync("#FirstName", "Нұрлан");
        await invalid.FillAsync("#LastName", "Әбенов");
        await invalid.FillAsync("#Email", "nurlan.abenov@example.com");
        await invalid.FillAsync("#Password", "password");
        await invalid.FillAsync("#ConfirmPassword", "password");
        await invalid.ClickAsync("[data-testid=register-form] button[type=submit]");
        await invalid.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.EndsWith("/Account/Register", invalid.Url);
        Assert.Contains("бұрыннан тіркелген", await invalid.TextContentAsync("[data-valmsg-for=Email]"));
        Assert.Contains("бас әріп", await invalid.TextContentAsync("[data-valmsg-for=Password]"));
        await ShotAsync(invalid, "03-register-validation.png", fullPage: true);
        await invalid.CloseAsync();

        await page.ClickAsync("[data-testid=register-form] button[type=submit]");
        await page.WaitForURLAsync("**/Dashboard");
        Assert.True(await page.Locator(".toast-success").IsVisibleAsync());
        Assert.Equal("Студент", (await page.TextContentAsync(".page-header [data-role=Student]"))!.Trim());
        await ShotAsync(page, "04-register-success.png");

        // ---------------------------------------------------------------- Login & redirect (new guest session)
        await using var visitor = await app.NewContextAsync("light", "kk-KZ", 1440, 900);
        var login = await visitor.NewPageAsync();

        await login.GotoAsync("/Students");
        Assert.EndsWith("/Account/Login?ReturnUrl=%2FStudents", login.Url);
        Assert.True(await login.Locator("[data-testid=login-required]").IsVisibleAsync());
        await ShotAsync(login, "06-guest-login-redirect.png");

        await login.GotoAsync("/Account/Login");
        await login.FillAsync("#Email", StudentEmail);
        await login.FillAsync("#Password", AppServerFixture.StudentPassword);
        await ShotAsync(login, "05-login.png");

        await login.ClickAsync("[data-testid=login-form] button[type=submit]");
        await login.WaitForURLAsync("**/Dashboard");
        Assert.Equal("Айгерім Сейітқали", (await login.TextContentAsync("[data-testid=dashboard-name]"))!.Trim());
        await ShotAsync(login, "07-student-dashboard.png");

        await login.GotoAsync("/Students");
        Assert.Equal(0, await login.Locator("[data-testid=delete-student]").CountAsync());
        Assert.True(await login.Locator("[data-testid=students-table]").IsVisibleAsync());
        await ShotAsync(login, "08-student-directory-no-delete.png");

        var denied = await login.GotoAsync("/Admin");
        Assert.Equal(403, denied!.Status);
        Assert.True(await login.Locator("[data-testid=access-denied]").IsVisibleAsync());
        await ShotAsync(login, "09-student-access-denied.png");

        await login.GotoAsync("/Profile");
        Assert.Equal("Студент", (await login.TextContentAsync("[data-testid=profile-role]"))!.Trim());
        await ShotAsync(login, "15-profile.png");

        // ---------------------------------------------------------------- Admin
        await using var adminContext = await app.NewContextAsync("light", "kk-KZ", 1440, 900);
        var admin = await adminContext.NewPageAsync();
        await admin.LoginAsync(AppServerFixture.AdminEmail, app.AdminPassword);
        Assert.EndsWith("/Admin", admin.Url);
        Assert.True(await admin.Locator("[data-testid=registration-chart]").IsVisibleAsync());
        await ShotAsync(admin, "10-admin-dashboard.png", fullPage: true);

        await admin.GotoAsync("/Students");
        Assert.True(await admin.Locator("[data-testid=delete-student]").CountAsync() >= 10);
        await ShotAsync(admin, "11-admin-students-with-delete.png");

        await admin.GotoAsync("/Students?search=" + Uri.EscapeDataString("Исаев"));
        Assert.Equal(1, await admin.Locator("tbody tr[data-student-id]").CountAsync());
        await admin.Locator("[data-testid=delete-student]").ClickAsync();
        await admin.Locator("#confirm-dialog").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        Assert.Contains("Арман Исаев", await admin.TextContentAsync("#confirm-dialog-message"));
        await ShotAsync(admin, "12-admin-delete-confirmation.png");

        await admin.ClickAsync("[data-dialog-confirm]");
        await admin.WaitForLoadStateAsync(LoadState.NetworkIdle);
        Assert.Contains("Арман Исаев", await admin.TextContentAsync(".toast-success .toast-message"));
        Assert.True(await admin.Locator("[data-testid=directory-no-results]").IsVisibleAsync());
        await ShotAsync(admin, "13-admin-delete-success.png");

        // The deleted student is really gone (unfiltered list and their login both fail).
        await admin.GotoAsync("/Students");
        Assert.DoesNotContain("Исаев", await admin.InnerTextAsync("main"));
        await using (var check = await app.NewContextAsync())
        {
            var checkPage = await check.NewPageAsync();
            await checkPage.GotoAsync("/Account/Login");
            await checkPage.FillAsync("#Email", "arman.isayev@example.com");
            await checkPage.FillAsync("#Password", AppServerFixture.StudentPassword);
            await checkPage.ClickAsync("[data-testid=login-form] button[type=submit]");
            await checkPage.WaitForLoadStateAsync(LoadState.NetworkIdle);
            Assert.Contains("/Account/Login", checkPage.Url);
        }

        await admin.GotoAsync("/Admin/Roles");
        Assert.True(await admin.Locator("[data-testid=permission-matrix]").IsVisibleAsync());
        await ShotAsync(admin, "14-roles-permissions.png", fullPage: true);

        // ---------------------------------------------------------------- Dark mode
        await using (var dark = await app.NewContextAsync("dark", "kk-KZ", 1440, 900))
        {
            var darkPage = await dark.NewPageAsync();
            await darkPage.LoginAsync(AppServerFixture.AdminEmail, app.AdminPassword);
            Assert.Equal("dark", await darkPage.GetAttributeAsync("html", "data-theme"));
            await ShotAsync(darkPage, "16-dark-mode.png", fullPage: true);
        }

        // ---------------------------------------------------------------- Localization
        foreach (var (culture, file, heading) in new[]
                 {
                     ("kk-KZ", "17-kazakh-localization.png", "Студенттер анықтамалығы"),
                     ("ru-RU", "18-russian-localization.png", "Справочник студентов"),
                     ("en-US", "19-english-localization.png", "Student directory")
                 })
        {
            await using var localized = await app.NewContextAsync("light", culture, 1440, 900);
            var localizedPage = await localized.NewPageAsync();
            await localizedPage.LoginAsync(StudentEmail, AppServerFixture.StudentPassword);
            await localizedPage.GotoAsync("/Students");
            Assert.Equal(heading, (await localizedPage.TextContentAsync("h1"))!.Trim());
            Assert.True(await localizedPage.Locator("[data-testid=pagination]").IsVisibleAsync());
            await ShotAsync(localizedPage, file, fullPage: true);
        }

        // ---------------------------------------------------------------- Mobile
        await using (var mobile = await app.NewContextAsync("light", "kk-KZ", 390, 844))
        {
            var mobilePage = await mobile.NewPageAsync();
            await mobilePage.LoginAsync(StudentEmail, AppServerFixture.StudentPassword);
            await mobilePage.GotoAsync("/Students");
            Assert.Equal(0, await mobilePage.HorizontalOverflowAsync());
            await ShotAsync(mobilePage, "20-mobile.png");
        }

        // Every file exists and is a non-trivial PNG.
        var files = Directory.GetFiles(Folder, "*.png");
        Assert.Equal(20, files.Length);
        foreach (var file in files)
        {
            var bytes = await File.ReadAllBytesAsync(file);
            Assert.True(bytes.Length > 10_000, $"{file} is suspiciously small");
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, bytes[..4]);
        }
    }
}

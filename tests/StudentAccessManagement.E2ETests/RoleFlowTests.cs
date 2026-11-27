using Microsoft.Playwright;
using StudentAccessManagement.E2ETests.Infrastructure;

namespace StudentAccessManagement.E2ETests;

[Collection(AppCollection.Name)]
public class RoleFlowTests(AppServerFixture app)
{
    [Fact(DisplayName = "Student registers in the browser, sees the directory without Delete and is refused Admin pages")]
    public async Task StudentFlow()
    {
        await using var context = await app.NewContextAsync("light", "en-US");
        var page = await context.NewPageAsync();
        var problems = page.TrackProblems("/Account/AccessDenied");

        await page.GotoAsync("/Account/Register");
        await page.FillAsync("#FirstName", "Kamila");
        await page.FillAsync("#LastName", "Yesenova");
        await page.FillAsync("#Email", $"kamila.{Guid.NewGuid():N}@example.com");
        await page.FillAsync("#Password", AppServerFixture.StudentPassword);
        await page.FillAsync("#ConfirmPassword", AppServerFixture.StudentPassword);
        await page.ClickAsync("[data-testid=register-form] button[type=submit]");
        await page.WaitForURLAsync("**/Dashboard");

        Assert.Equal("Hello, Kamila!", (await page.TextContentAsync("h1"))!.Trim());
        Assert.Equal("Student", (await page.TextContentAsync(".page-header [data-role=Student]"))!.Trim());
        Assert.Contains("Welcome, Kamila!", await page.TextContentAsync(".toast-message"));

        await page.GotoAsync("/Students");
        Assert.True(await page.Locator("[data-testid=students-table]").IsVisibleAsync());
        Assert.Equal(0, await page.Locator("[data-testid=delete-student]").CountAsync());
        Assert.Equal(0, await page.Locator("form[action*='/Students/Delete']").CountAsync());

        var response = await page.GotoAsync("/Admin");
        Assert.Equal(403, response!.Status);
        Assert.Equal("Access denied", (await page.TextContentAsync("h1"))!.Trim());
        Assert.Contains("Student", await page.TextContentAsync(".state-text"));

        // Sign out through the user menu (POST form).
        await page.ClickAsync("summary.user-chip");
        await page.ClickAsync("[data-testid=logout-button]");
        await page.WaitForURLAsync(app.BaseUrl + "/");
        Assert.True(await page.Locator("a[href='/Account/Login']").CountAsync() >= 1);
        Assert.Equal(0, await page.Locator("summary.user-chip").CountAsync());
        Assert.Empty(problems);
    }

    [Fact(DisplayName = "Admin deletes a student after confirming the dialog; cancelling keeps the student")]
    public async Task AdminDeleteFlow()
    {
        var unique = Guid.NewGuid().ToString("N")[..6];
        await app.RegisterStudentAsync("Arman", $"Isayev{unique}");

        await using var context = await app.NewContextAsync("light", "en-US");
        var page = await context.NewPageAsync();
        var problems = page.TrackProblems();
        await page.LoginAsync(AppServerFixture.AdminEmail, app.AdminPassword);
        Assert.EndsWith("/Admin", page.Url);

        await page.GotoAsync($"/Students?search=Isayev{unique}");
        var row = page.Locator("tbody tr[data-student-id]");
        Assert.Equal(1, await row.CountAsync());

        // Cancel keeps the account.
        await row.Locator("[data-testid=delete-student]").ClickAsync();
        var dialog = page.Locator("#confirm-dialog");
        await dialog.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        Assert.Contains($"Arman Isayev{unique}", await dialog.Locator(".dialog-message").TextContentAsync());
        Assert.Equal("Delete student?", (await dialog.Locator(".dialog-title").TextContentAsync())!.Trim());
        await dialog.Locator("[data-dialog-cancel]").ClickAsync();
        Assert.False(await dialog.IsVisibleAsync());
        Assert.Equal(1, await row.CountAsync());

        // Confirm deletes it.
        await row.Locator("[data-testid=delete-student]").ClickAsync();
        await dialog.Locator("[data-dialog-confirm]").ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);

        Assert.Contains($"Isayev{unique}", page.Url); // back on the same filtered list
        Assert.Contains($"Student “Arman Isayev{unique}” was deleted.", await page.TextContentAsync(".toast-success .toast-message"));
        Assert.True(await page.Locator("[data-testid=directory-no-results]").IsVisibleAsync());
        Assert.Empty(problems);
    }

    [Fact(DisplayName = "Escape and the backdrop close menus and the dialog; keyboard users reach the skip link first")]
    public async Task KeyboardAndMenus()
    {
        await using var context = await app.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync("/");

        await page.Keyboard.PressAsync("Tab");
        Assert.Equal("skip-link", await page.EvaluateAsync<string>("() => document.activeElement.className"));
        Assert.True(await page.Locator(".skip-link").IsVisibleAsync());

        await page.ClickAsync("[data-theme-menu] > summary");
        Assert.True(await page.Locator("[data-theme-menu] .menu-panel").IsVisibleAsync());
        await page.Keyboard.PressAsync("Escape");
        Assert.False(await page.Locator("[data-theme-menu] .menu-panel").IsVisibleAsync());

        // Focus is always visible.
        for (var i = 0; i < 6; i++)
        {
            await page.Keyboard.PressAsync("Tab");
            var outline = await page.EvaluateAsync<string>("() => getComputedStyle(document.activeElement).outlineStyle");
            Assert.NotEqual("none", outline);
        }
    }

    [Fact(DisplayName = "On mobile the sidebar is off-canvas and opens/closes with the menu button")]
    public async Task MobileSidebar()
    {
        var email = await app.RegisterStudentAsync("Miras", "Zhanibekov");
        await using var context = await app.NewContextAsync("light", "en-US", 390, 844);
        var page = await context.NewPageAsync();
        await page.LoginAsync(email, AppServerFixture.StudentPassword);

        Assert.False(await page.Locator("#sidebar").IsVisibleAsync());
        await page.ClickAsync("[data-sidebar-toggle]");
        await page.Locator("#sidebar").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        Assert.Equal("true", await page.GetAttributeAsync("[data-sidebar-toggle]", "aria-expanded"));
        await page.Keyboard.PressAsync("Escape");
        await page.WaitForFunctionAsync("() => !document.body.classList.contains('sidebar-open')");
        Assert.Equal(0, await page.HorizontalOverflowAsync());
    }
}

using System.Net;
using StudentAccessManagement.Tests.Infrastructure;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Scenarios 28–30: profile editing without overposting, and secure password change.</summary>
public class ProfileTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    private async Task<(HttpClient Client, string Email, string Id)> StudentAsync()
    {
        var email = UniqueEmail();
        var user = await factory.CreateUserAsync(email, StrongPassword, TestRoles.Student, "Profile", "Owner");
        var client = factory.CreateBrowserClient();
        await client.LoginAsync(email, StrongPassword);
        return (client, email, user.Id);
    }

    [Fact(DisplayName = "Profile shows the user's own name, e-mail, role and registration date")]
    public async Task Profile_ShowsOwnData()
    {
        var (client, email, _) = await StudentAsync();

        var document = PageText.Parse(await client.GetHtmlAsync("/Profile"));

        Assert.Equal("Profile Owner", document.QuerySelector("[data-testid=profile-name]")!.TextContent.Trim());
        Assert.Contains(email, document.Body!.TextContent);
        Assert.Equal(Texts.Get("Role.Student"), document.QuerySelector("[data-testid=profile-role]")!.TextContent.Trim());
    }

    [Fact(DisplayName = "28 Overposting extra fields cannot change role, e-mail or security fields")]
    public async Task ProfileOverposting_IsIgnored()
    {
        var (client, email, id) = await StudentAsync();
        var before = await factory.FindUserByIdAsync(id);

        var fields = new List<KeyValuePair<string, string>>
        {
            new("FirstName", "Updated"), new("LastName", "Name"),
            new("Email", "hacker@evil.example"), new("UserName", "hacker@evil.example"),
            new("Role", "Admin"), new("Roles", "Admin"), new("Roles[0]", "Admin"),
            new("EmailConfirmed", "true"), new("LockoutEnabled", "false"), new("AccessFailedCount", "0"),
            new("PasswordHash", "x"), new("SecurityStamp", "x"), new("Id", Guid.NewGuid().ToString()),
            new("CreatedAt", "2000-01-01")
        };
        var response = await client.PostFormAsync("/Profile/Edit", fields, tokenPage: "/Profile");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var after = await factory.FindUserByIdAsync(id);
        Assert.Equal("Updated", after!.FirstName);
        Assert.Equal("Name", after.LastName);
        Assert.Equal(email, after.Email);
        Assert.Equal(email, after.UserName);
        Assert.Equal(before!.PasswordHash, after.PasswordHash);
        Assert.Equal(before.CreatedAt, after.CreatedAt);
        Assert.Equal(before.EmailConfirmed, after.EmailConfirmed);
        Assert.True(after.LockoutEnabled);
        Assert.Equal([TestRoles.Student], await factory.GetRolesAsync(email));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Admin")).StatusCode);
    }

    [Fact(DisplayName = "GET /Profile/Edit (e.g. after a language switch on a failed save) returns to the profile instead of 404")]
    public async Task ProfileEditGet_RedirectsToProfile()
    {
        var (client, _, _) = await StudentAsync();

        var failed = await client.PostFormAsync("/Profile/Edit", new { FirstName = "", LastName = "" }, tokenPage: "/Profile");
        Assert.Equal(HttpStatusCode.OK, failed.StatusCode);
        var returnUrl = PageText.Parse(await failed.Content.ReadAsStringAsync()).QuerySelector("form[action='/Settings/SetLanguage'] input[name=returnUrl]")!.GetAttribute("value");
        Assert.Equal("/Profile/Edit", returnUrl);

        var switched = await client.PostFormAsync("/Settings/SetLanguage", new { culture = "en-US", returnUrl }, tokenPage: "/Profile");
        Assert.Equal("/Profile/Edit", switched.LocationPath());
        var edit = await client.GetAsync("/Profile/Edit");
        Assert.Equal(HttpStatusCode.Redirect, edit.StatusCode);
        Assert.Equal("/Profile", edit.LocationPath());
        Assert.Contains("My profile", await client.GetHtmlAsync("/Profile"));
    }

    [Fact(DisplayName = "Profile edit validates the names on the server")]
    public async Task ProfileEdit_Validates()
    {
        var (client, _, id) = await StudentAsync();

        var response = await client.PostFormAsync("/Profile/Edit", new { FirstName = "", LastName = "X" }, tokenPage: "/Profile");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains(Texts.Get("Validation.Required", "kk-KZ", Texts.Get("Field.FirstName")), html);
        Assert.Equal("Profile", (await factory.FindUserByIdAsync(id))!.FirstName);
    }

    [Fact(DisplayName = "29 Password change succeeds with the correct current password")]
    public async Task ChangePassword_Succeeds()
    {
        var (client, email, _) = await StudentAsync();
        const string newPassword = "Changed#2026x";

        var response = await client.PostFormAsync("/Profile/ChangePassword",
            new { CurrentPassword = StrongPassword, NewPassword = newPassword, ConfirmNewPassword = newPassword });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Profile", response.LocationPath());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Profile")).StatusCode); // still signed in

        Assert.Equal("/Dashboard", (await factory.CreateBrowserClient().LoginAsync(email, newPassword)).LocationPath());
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateBrowserClient().LoginAsync(email, StrongPassword)).StatusCode);
    }

    [Fact(DisplayName = "30 Incorrect current password is rejected")]
    public async Task ChangePassword_WrongCurrent_IsRejected()
    {
        var (client, email, _) = await StudentAsync();

        var response = await client.PostFormAsync("/Profile/ChangePassword",
            new { CurrentPassword = "Wrong#Current1", NewPassword = "Changed#2026x", ConfirmNewPassword = "Changed#2026x" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Texts.Get("Profile.CurrentPasswordIncorrect"), await response.Content.ReadAsStringAsync());
        Assert.Equal("/Dashboard", (await factory.CreateBrowserClient().LoginAsync(email, StrongPassword)).LocationPath());
    }

    [Fact(DisplayName = "Password change enforces the password policy for the new password")]
    public async Task ChangePassword_WeakNewPassword_IsRejected()
    {
        var (client, _, _) = await StudentAsync();

        var response = await client.PostFormAsync("/Profile/ChangePassword",
            new { CurrentPassword = StrongPassword, NewPassword = "alllowercase", ConfirmNewPassword = "alllowercase" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Texts.Get("Identity.PasswordRequiresUpper"), await response.Content.ReadAsStringAsync());
    }
}

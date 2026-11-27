using System.Net;
using StudentAccessManagement.Tests.Infrastructure;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Scenarios 12–14 and 23–26: sign-in, lockout, sign-out and open-redirect protection.</summary>
public class LoginLogoutTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    private async Task<string> CreateStudentAsync()
    {
        var email = UniqueEmail();
        await factory.CreateUserAsync(email, StrongPassword, TestRoles.Student, "Login", "Tester");
        return email;
    }

    private static string? ModelError(string html) =>
        PageText.Parse(html).QuerySelector(".validation-summary-errors li")?.TextContent.Trim();

    [Fact(DisplayName = "12 Valid credentials sign the user in with a secure cookie")]
    public async Task ValidLogin_Succeeds()
    {
        var email = await CreateStudentAsync();
        var client = factory.CreateBrowserClient();

        var response = await client.LoginAsync(email, StrongPassword);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.LocationPath());

        var authCookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("StudentAccess.Auth="));
        Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);

        var user = await factory.FindUserByEmailAsync(email);
        Assert.NotNull(user!.LastLoginAt);
        Assert.True(DateTime.UtcNow - user.LastLoginAt.Value < TimeSpan.FromMinutes(1));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact(DisplayName = "13 Wrong credentials fail with one generic message (no account enumeration)")]
    public async Task InvalidLogin_Fails()
    {
        var email = await CreateStudentAsync();

        var wrongPassword = await factory.CreateBrowserClient().LoginAsync(email, "Wrong#Password1");
        var unknownUser = await factory.CreateBrowserClient().LoginAsync(UniqueEmail("nobody"), "Wrong#Password1");

        Assert.Equal(HttpStatusCode.OK, wrongPassword.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknownUser.StatusCode);
        var generic = Texts.Get("Account.Login.Invalid");
        Assert.Equal(generic, ModelError(await wrongPassword.Content.ReadAsStringAsync()));
        Assert.Equal(generic, ModelError(await unknownUser.Content.ReadAsStringAsync()));
        Assert.False(wrongPassword.Headers.TryGetValues("Set-Cookie", out var cookies)
                     && cookies.Any(c => c.StartsWith("StudentAccess.Auth=")));
    }

    [Fact(DisplayName = "14 Five failed attempts lock the account, even for the correct password")]
    public async Task Lockout_AfterFiveFailures()
    {
        var email = await CreateStudentAsync();
        var client = factory.CreateBrowserClient();

        for (var i = 0; i < 5; i++)
        {
            await client.LoginAsync(email, "Wrong#Password1");
        }

        var user = await factory.FindUserByEmailAsync(email);
        Assert.NotNull(user!.LockoutEnd);
        Assert.True(user.LockoutEnd > DateTimeOffset.UtcNow.AddMinutes(10));

        var correct = await client.LoginAsync(email, StrongPassword);
        Assert.Equal(HttpStatusCode.OK, correct.StatusCode);
        Assert.Equal(Texts.Get("Account.Login.Invalid"), ModelError(await correct.Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact(DisplayName = "14b A locked account and an unknown e-mail produce the same response (no enumeration via lockout)")]
    public async Task Lockout_DoesNotRevealAccounts()
    {
        var existing = await CreateStudentAsync();
        var unknown = UniqueEmail("unknown");

        async Task<string?> SixthAttemptAsync(string email)
        {
            var client = factory.CreateBrowserClient();
            HttpResponseMessage? last = null;
            for (var i = 0; i < 6; i++)
            {
                last = await client.LoginAsync(email, "Wrong#Password1");
            }

            Assert.Equal(HttpStatusCode.OK, last!.StatusCode);
            return ModelError(await last.Content.ReadAsStringAsync());
        }

        var lockedMessage = await SixthAttemptAsync(existing);
        var unknownMessage = await SixthAttemptAsync(unknown);

        Assert.NotNull((await factory.FindUserByEmailAsync(existing))!.LockoutEnd); // really locked
        Assert.Equal(unknownMessage, lockedMessage);
        Assert.Equal(Texts.Get("Account.Login.Invalid"), lockedMessage);
    }

    [Fact(DisplayName = "24 POST logout with a token signs the user out")]
    public async Task LogoutPost_Succeeds()
    {
        var email = await CreateStudentAsync();
        var client = factory.CreateBrowserClient();
        await client.LoginAsync(email, StrongPassword);

        var response = await client.PostFormAsync("/Account/Logout", Array.Empty<KeyValuePair<string, string>>(), tokenPage: "/Dashboard");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.LocationPath());
        var dashboard = await client.GetAsync("/Dashboard");
        Assert.Equal(HttpStatusCode.Redirect, dashboard.StatusCode);
        Assert.StartsWith("/Account/Login", dashboard.LocationPath());
    }

    [Fact(DisplayName = "25 GET /Account/Logout does not sign the user out")]
    public async Task LogoutGet_DoesNotSignOut()
    {
        var email = await CreateStudentAsync();
        var client = factory.CreateBrowserClient();
        await client.LoginAsync(email, StrongPassword);

        var response = await client.GetAsync("/Account/Logout");

        // There is no GET endpoint for Logout: the request is refused (404/405) and nothing happens.
        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.False(response.Headers.TryGetValues("Set-Cookie", out var cookies) && cookies.Any(c => c.StartsWith("StudentAccess.Auth=")));
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact(DisplayName = "23 POST without antiforgery token is rejected (logout)")]
    public async Task LogoutWithoutToken_IsRejected()
    {
        var email = await CreateStudentAsync();
        var client = factory.CreateBrowserClient();
        await client.LoginAsync(email, StrongPassword);

        var response = await client.PostAsync("/Account/Logout", new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/Dashboard")).StatusCode);
    }

    [Fact(DisplayName = "23b Login POST without antiforgery token is rejected")]
    public async Task LoginWithoutToken_IsRejected()
    {
        var email = await CreateStudentAsync();
        var response = await factory.CreateBrowserClient().PostFormAsync("/Account/Login",
            new { Email = email, Password = StrongPassword }, includeToken: false);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory(DisplayName = "26 External ReturnUrl values are ignored after sign-in")]
    [InlineData("https://evil.example/steal")]
    [InlineData("//evil.example/steal")]
    [InlineData("/\\evil.example")]
    [InlineData("javascript:alert(1)")]
    public async Task ExternalReturnUrl_IsRejected(string returnUrl)
    {
        var email = await CreateStudentAsync();

        var response = await factory.CreateBrowserClient().LoginAsync(email, StrongPassword, returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.LocationPath());
    }

    [Fact(DisplayName = "26b A local ReturnUrl is honoured")]
    public async Task LocalReturnUrl_IsUsed()
    {
        var email = await CreateStudentAsync();

        var response = await factory.CreateBrowserClient().LoginAsync(email, StrongPassword, "/Students?page=1");

        Assert.Equal("/Students?page=1", response.LocationPath());
    }

    [Fact(DisplayName = "26c The login page drops an external ReturnUrl from its form")]
    public async Task LoginPage_DropsExternalReturnUrl()
    {
        var html = await factory.CreateBrowserClient().GetHtmlAsync("/Account/Login?ReturnUrl=https%3A%2F%2Fevil.example");
        var hidden = PageText.Parse(html).QuerySelector("input[name=ReturnUrl]");

        Assert.NotNull(hidden);
        Assert.True(string.IsNullOrEmpty(hidden!.GetAttribute("value")));

        // No link, form action or field value points to the external site.
        var external = PageText.Parse(html).All
            .SelectMany(e => new[] { e.GetAttribute("href"), e.GetAttribute("action"), e.GetAttribute("value") })
            .Where(v => v is not null && (v.StartsWith("https://evil", StringComparison.OrdinalIgnoreCase) || v.StartsWith("//evil", StringComparison.OrdinalIgnoreCase)));
        Assert.Empty(external);
    }
}

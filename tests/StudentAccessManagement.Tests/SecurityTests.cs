using System.Net;
using StudentAccessManagement.Tests.Infrastructure;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Cross-cutting security checks: headers, cookies, error pages, password storage and logging.</summary>
public class SecurityTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    [Fact(DisplayName = "Security headers and a strict Content-Security-Policy are sent")]
    public async Task SecurityHeaders_ArePresent()
    {
        var response = await factory.CreateBrowserClient().GetAsync("/");

        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("DENY", response.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("strict-origin-when-cross-origin", response.Headers.GetValues("Referrer-Policy").Single());
        var csp = response.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("script-src 'self'", csp);
        Assert.Contains("frame-ancestors 'none'", csp);
        Assert.DoesNotContain("unsafe-inline", csp);
    }

    [Fact(DisplayName = "HSTS is sent outside Development")]
    public async Task Hsts_IsSent()
    {
        var client = factory.CreateBrowserClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Host = "studentaccess.example"; // HSTS is skipped for localhost by design
        var response = await client.SendAsync(request);

        Assert.True(response.Headers.Contains("Strict-Transport-Security"));
    }

    [Fact(DisplayName = "Antiforgery cookie is HttpOnly, Secure and SameSite=Strict")]
    public async Task AntiforgeryCookie_IsHardened()
    {
        var response = await factory.CreateBrowserClient().GetAsync("/Account/Login");
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("StudentAccess.Antiforgery="));

        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "Passwords are stored only as Identity hashes")]
    public async Task Passwords_AreHashed()
    {
        var email = UniqueEmail();
        await factory.CreateBrowserClient().RegisterAsync(email);
        var user = await factory.FindUserByEmailAsync(email);

        Assert.NotNull(user!.PasswordHash);
        Assert.NotEqual(StrongPassword, user.PasswordHash);
        Assert.StartsWith("AQAAAA", user.PasswordHash); // Identity V3 format (PBKDF2)
    }

    [Fact(DisplayName = "Passwords and tokens never appear in the application log")]
    public async Task Logs_DoNotContainSecrets()
    {
        var email = UniqueEmail("logcheck");
        const string password = "Log#Secret2026";
        var client = factory.CreateBrowserClient();
        await client.RegisterAsync(email, password: password);
        await factory.CreateBrowserClient().LoginAsync(email, "Wrong#Secret2026");
        var token = await client.GetAntiforgeryTokenAsync("/Profile");

        var log = string.Join("\n", factory.Logs.Messages);
        Assert.Contains("New student account registered", log);
        Assert.DoesNotContain(password, log);
        Assert.DoesNotContain("Wrong#Secret2026", log);
        Assert.DoesNotContain(token, log);
        Assert.DoesNotContain(TestWebApplicationFactory.AdminPassword, log);
        Assert.DoesNotContain((await factory.FindUserByEmailAsync(email))!.PasswordHash!, log);
    }

    [Fact(DisplayName = "500 page hides exception details in Production-like environments")]
    public async Task ServerError_HidesDetails()
    {
        var response = await factory.CreateBrowserClient().GetAsync(TestWebApplicationFactory.ThrowPath);
        var html = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains(Texts.Get("Error.500.Title"), html);
        Assert.DoesNotContain(TestWebApplicationFactory.SecretExceptionText, html);
        Assert.DoesNotContain("InvalidOperationException", html);
        Assert.DoesNotContain("StackTrace", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact(DisplayName = "404 page is friendly and localized")]
    public async Task NotFound_IsLocalized()
    {
        var response = await factory.CreateBrowserClient().GetAsync("/this/page/does/not/exist");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(Texts.Get("Error.404.Title"), await response.Content.ReadAsStringAsync());
    }

    [Fact(DisplayName = "User input is HTML-encoded by Razor (no stored XSS)")]
    public async Task UserInput_IsEncoded()
    {
        var client = factory.CreateBrowserClient();
        await client.RegisterAsync(UniqueEmail(), "<script>alert(1)</script>", "Xss");

        var html = await client.GetHtmlAsync("/Dashboard");

        Assert.DoesNotContain("<script>alert(1)</script>", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", html);
    }

    [Fact(DisplayName = "Every form that changes state carries an antiforgery token")]
    public async Task Forms_HaveAntiforgeryTokens()
    {
        foreach (var url in new[] { "/Account/Login", "/Account/Register" })
        {
            var document = PageText.Parse(await factory.CreateBrowserClient().GetHtmlAsync(url));
            foreach (var form in document.QuerySelectorAll("form[method=post]"))
            {
                Assert.NotNull(form.QuerySelector("input[name=__RequestVerificationToken]"));
            }
        }
    }
}

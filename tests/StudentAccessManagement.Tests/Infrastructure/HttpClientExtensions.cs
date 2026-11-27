using System.Net;
using System.Text.RegularExpressions;

namespace StudentAccessManagement.Tests.Infrastructure;

public static partial class HttpClientExtensions
{
    public const string StrongPassword = "Student#2026";

    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRegex();

    public static string ExtractAntiforgeryToken(string html)
    {
        var match = AntiforgeryRegex().Match(html);
        Assert.True(match.Success, "No antiforgery token found in the page.");
        return WebUtility.HtmlDecode(match.Groups[1].Value);
    }

    /// <summary>GETs a page (which also sets the antiforgery cookie) and returns its form token.</summary>
    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string pageUrl)
    {
        var response = await client.GetAsync(pageUrl);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return ExtractAntiforgeryToken(await response.Content.ReadAsStringAsync());
    }

    /// <summary>Posts a form like a browser does: the token is taken from <paramref name="tokenPage"/>.</summary>
    public static async Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string url, IEnumerable<KeyValuePair<string, string>> fields, string? tokenPage = null, bool includeToken = true)
    {
        var data = fields.ToList();
        if (includeToken)
        {
            data.Add(new("__RequestVerificationToken", await client.GetAntiforgeryTokenAsync(tokenPage ?? url)));
        }

        return await client.PostAsync(url, new FormUrlEncodedContent(data));
    }

    public static Task<HttpResponseMessage> PostFormAsync(
        this HttpClient client, string url, object fields, string? tokenPage = null, bool includeToken = true) =>
        client.PostFormAsync(url, ToPairs(fields), tokenPage, includeToken);

    public static IEnumerable<KeyValuePair<string, string>> ToPairs(object fields) =>
        fields.GetType().GetProperties().Select(p => new KeyValuePair<string, string>(p.Name, p.GetValue(fields)?.ToString() ?? string.Empty));

    public static Task<HttpResponseMessage> RegisterAsync(
        this HttpClient client, string email, string firstName = "Test", string lastName = "Student", string password = StrongPassword, string? confirm = null) =>
        client.PostFormAsync("/Account/Register", new
        {
            FirstName = firstName,
            LastName = lastName,
            Email = email,
            Password = password,
            ConfirmPassword = confirm ?? password
        });

    public static Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password, string? returnUrl = null) =>
        client.PostFormAsync("/Account/Login", new
        {
            Email = email,
            Password = password,
            RememberMe = "false",
            ReturnUrl = returnUrl ?? string.Empty
        });

    public static async Task<string> GetHtmlAsync(this HttpClient client, string url, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await client.GetAsync(url);
        Assert.Equal(expected, response.StatusCode);
        return await response.Content.ReadAsStringAsync();
    }

    public static string? LocationPath(this HttpResponseMessage response)
    {
        var location = response.Headers.Location;
        if (location is null)
        {
            return null;
        }

        return location.IsAbsoluteUri ? location.PathAndQuery : location.OriginalString;
    }

    public static string UniqueEmail(string prefix = "student") => $"{prefix}.{Guid.NewGuid():N}@example.com";
}

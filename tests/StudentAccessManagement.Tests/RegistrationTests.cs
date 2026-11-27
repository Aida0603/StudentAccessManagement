using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentAccessManagement.Tests.Infrastructure;
using StudentAccessManagement.Web.Data;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Scenarios 4–11: registration, validation and the server-assigned Student role.</summary>
public class RegistrationTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    private Task<int> CountUsersAsync() =>
        factory.WithServicesAsync(sp => sp.GetRequiredService<AppDbContext>().Users.CountAsync());

    private static List<string> FieldErrors(string html) =>
        PageText.Parse(html).QuerySelectorAll(".field-validation-error").Select(e => e.TextContent.Trim()).ToList();

    [Fact(DisplayName = "04 Valid registration creates a hashed account, signs in and redirects to the dashboard")]
    public async Task ValidRegistration_Succeeds()
    {
        var client = factory.CreateBrowserClient();
        var email = UniqueEmail();

        var response = await client.RegisterAsync(email, "Айгерім", "Сейітқали");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.LocationPath());

        var user = await factory.FindUserByEmailAsync(email);
        Assert.NotNull(user);
        Assert.Equal("Айгерім", user.FirstName);
        Assert.Equal("Сейітқали", user.LastName);
        Assert.Equal("АЙГЕРІМ СЕЙІТҚАЛИ", user.NormalizedFullName);
        Assert.False(string.IsNullOrEmpty(user.PasswordHash));
        Assert.DoesNotContain(StrongPassword, user.PasswordHash);
        Assert.NotNull(user.LastLoginAt);

        // The new user is signed in immediately.
        var dashboard = await client.GetHtmlAsync("/Dashboard");
        Assert.Contains("Айгерім", dashboard);
        Assert.Contains(Texts.Get("Toast.Registered", "kk-KZ", "Айгерім"), dashboard);
    }

    [Fact(DisplayName = "05 Empty registration form is rejected by server-side validation")]
    public async Task EmptyRegistration_Fails()
    {
        var client = factory.CreateBrowserClient();
        var before = await CountUsersAsync();

        var response = await client.PostFormAsync("/Account/Register",
            new { FirstName = "", LastName = "", Email = "", Password = "", ConfirmPassword = "" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var errors = FieldErrors(await response.Content.ReadAsStringAsync());
        Assert.Contains(Texts.Get("Validation.Required", "kk-KZ", Texts.Get("Field.FirstName")), errors);
        Assert.Contains(Texts.Get("Validation.Required", "kk-KZ", Texts.Get("Field.LastName")), errors);
        Assert.Contains(Texts.Get("Validation.Required", "kk-KZ", Texts.Get("Field.Email")), errors);
        Assert.Contains(Texts.Get("Validation.Required", "kk-KZ", Texts.Get("Field.Password")), errors);
        Assert.Contains(Texts.Get("Validation.Required", "kk-KZ", Texts.Get("Field.ConfirmPassword")), errors);
        Assert.Equal(before, await CountUsersAsync());
    }

    [Fact(DisplayName = "06 Invalid e-mail address is rejected")]
    public async Task InvalidEmail_Fails()
    {
        var client = factory.CreateBrowserClient();
        var before = await CountUsersAsync();

        var response = await client.RegisterAsync("not-an-email");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Texts.Get("Validation.Email"), FieldErrors(await response.Content.ReadAsStringAsync()));
        Assert.Equal(before, await CountUsersAsync());
    }

    [Fact(DisplayName = "07 Duplicate e-mail (any letter case) is rejected")]
    public async Task DuplicateEmail_Fails()
    {
        var email = UniqueEmail();
        Assert.Equal(HttpStatusCode.Redirect, (await factory.CreateBrowserClient().RegisterAsync(email)).StatusCode);

        var response = await factory.CreateBrowserClient().RegisterAsync(email.ToUpperInvariant());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Texts.Get("Account.Register.EmailTaken"), FieldErrors(await response.Content.ReadAsStringAsync()));
        var count = await factory.WithServicesAsync(sp =>
            sp.GetRequiredService<AppDbContext>().Users.CountAsync(u => u.NormalizedEmail == email.ToUpperInvariant()));
        Assert.Equal(1, count);
    }

    [Fact(DisplayName = "08 Weak password is rejected with the Identity password rules")]
    public async Task WeakPassword_Fails()
    {
        var client = factory.CreateBrowserClient();
        var email = UniqueEmail();

        var response = await client.RegisterAsync(email, password: "password");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        // All broken rules are reported together under the Password field.
        var passwordError = Assert.Single(FieldErrors(await response.Content.ReadAsStringAsync()));
        Assert.Contains(Texts.Get("Identity.PasswordRequiresUpper"), passwordError);
        Assert.Contains(Texts.Get("Identity.PasswordRequiresDigit"), passwordError);
        Assert.Contains(Texts.Get("Identity.PasswordRequiresNonAlphanumeric"), passwordError);
        Assert.Null(await factory.FindUserByEmailAsync(email));
    }

    [Fact(DisplayName = "08b Too short password is rejected before reaching Identity")]
    public async Task ShortPassword_Fails()
    {
        var email = UniqueEmail();
        var response = await factory.CreateBrowserClient().RegisterAsync(email, password: "Ab1!");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Texts.Get("Validation.StringLengthRange", "kk-KZ", Texts.Get("Field.Password"), 100, 8),
            FieldErrors(await response.Content.ReadAsStringAsync()));
        Assert.Null(await factory.FindUserByEmailAsync(email));
    }

    [Fact(DisplayName = "09 Mismatched password confirmation is rejected")]
    public async Task MismatchedPasswords_Fail()
    {
        var email = UniqueEmail();
        var response = await factory.CreateBrowserClient().RegisterAsync(email, confirm: "Different#2026");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(Texts.Get("Validation.PasswordsDoNotMatch"), FieldErrors(await response.Content.ReadAsStringAsync()));
        Assert.Null(await factory.FindUserByEmailAsync(email));
    }

    [Fact(DisplayName = "10 A new user receives exactly the Student role")]
    public async Task NewUser_GetsStudentRole()
    {
        var email = UniqueEmail();
        await factory.CreateBrowserClient().RegisterAsync(email);

        var roles = await factory.GetRolesAsync(email);

        Assert.Equal([TestRoles.Student], roles);
    }

    [Fact(DisplayName = "11 A forged Role=Admin form field does not elevate privileges")]
    public async Task ForgedRoleParameter_DoesNotElevate()
    {
        var client = factory.CreateBrowserClient();
        var email = UniqueEmail("forged");
        var fields = new List<KeyValuePair<string, string>>
        {
            new("FirstName", "Forged"), new("LastName", "Attempt"), new("Email", email),
            new("Password", StrongPassword), new("ConfirmPassword", StrongPassword),
            new("Role", "Admin"), new("Roles", "Admin"), new("Roles[0]", "Admin"), new("IsAdmin", "true")
        };

        var response = await client.PostFormAsync("/Account/Register", fields);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal([TestRoles.Student], await factory.GetRolesAsync(email));

        var admin = await client.GetAsync("/Admin");
        Assert.StartsWith("/Account/AccessDenied", admin.LocationPath());
    }

    [Fact(DisplayName = "Signed-in users are sent to the dashboard instead of registering again")]
    public async Task SignedInUser_CannotOpenRegister()
    {
        var client = factory.CreateBrowserClient();
        await client.RegisterAsync(UniqueEmail());

        var response = await client.GetAsync("/Account/Register");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.LocationPath());
    }
}

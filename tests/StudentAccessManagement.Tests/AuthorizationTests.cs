using System.Net;
using StudentAccessManagement.Tests.Infrastructure;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Scenarios 1–3 and 15–23: what Guest, Student and Admin may (not) do — verified on the server.</summary>
public class AuthorizationTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    private async Task<(HttpClient Client, string Email, string Id)> StudentAsync(string first = "Aruzhan", string last = "Kassymova")
    {
        var email = UniqueEmail();
        var user = await factory.CreateUserAsync(email, StrongPassword, TestRoles.Student, first, last);
        var client = factory.CreateBrowserClient();
        Assert.Equal(HttpStatusCode.Redirect, (await client.LoginAsync(email, StrongPassword)).StatusCode);
        return (client, email, user.Id);
    }

    private async Task<HttpClient> AdminAsync()
    {
        var client = factory.CreateBrowserClient();
        var response = await client.LoginAsync(TestWebApplicationFactory.AdminEmail, TestWebApplicationFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return client;
    }

    private static Task<HttpResponseMessage> DeleteAsync(HttpClient client, string id, string tokenPage = "/Students") =>
        client.PostFormAsync($"/Students/Delete/{id}", Array.Empty<KeyValuePair<string, string>>(), tokenPage);

    // ------------------------------------------------------------------ Guest

    [Fact(DisplayName = "01 Guest can open the Home page")]
    public async Task Guest_CanAccessHome()
    {
        var html = await factory.CreateBrowserClient().GetHtmlAsync("/");
        Assert.Contains(Texts.Get("Home.Headline"), html);
    }

    [Theory(DisplayName = "02/03 Guest is redirected to Login for protected pages")]
    [InlineData("/Students")]
    [InlineData("/Students/Details/anything")]
    [InlineData("/Dashboard")]
    [InlineData("/Profile")]
    [InlineData("/Profile/ChangePassword")]
    [InlineData("/Admin")]
    [InlineData("/Admin/Roles")]
    public async Task Guest_IsRedirectedToLogin(string url)
    {
        var response = await factory.CreateBrowserClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Account/Login?ReturnUrl={Uri.EscapeDataString(url)}", response.LocationPath());
    }

    // ---------------------------------------------------------------- Student

    [Fact(DisplayName = "15 Student can open the Students Directory")]
    public async Task Student_CanAccessDirectory()
    {
        var (client, _, id) = await StudentAsync("Directory", "Reader");

        var html = await client.GetHtmlAsync("/Students");
        var document = PageText.Parse(html);

        Assert.Contains(Texts.Get("Students.Title"), document.QuerySelector("h1")!.TextContent);
        Assert.NotNull(document.QuerySelector($"tr[data-student-id='{id}']"));
    }

    [Fact(DisplayName = "16 Student does not see any Delete controls")]
    public async Task Student_DoesNotSeeDeleteButtons()
    {
        var (client, _, _) = await StudentAsync();
        var (_, _, otherId) = await StudentAsync("Other", "Student");

        foreach (var url in new[] { "/Students", $"/Students/Details/{otherId}" })
        {
            var document = PageText.Parse(await client.GetHtmlAsync(url));
            Assert.Empty(document.QuerySelectorAll("[data-testid=delete-student]"));
            Assert.Empty(document.QuerySelectorAll("form[action*='/Students/Delete']"));
            Assert.DoesNotContain(Texts.Get("Common.Delete"), document.QuerySelector("main")!.TextContent);
        }
    }

    [Fact(DisplayName = "Student directory does not expose other students' e-mail addresses")]
    public async Task Student_DoesNotSeeOtherEmails()
    {
        var (client, _, _) = await StudentAsync();
        var (_, otherEmail, otherId) = await StudentAsync("Private", "Person");

        Assert.DoesNotContain(otherEmail, await client.GetHtmlAsync("/Students"));
        Assert.DoesNotContain(otherEmail, await client.GetHtmlAsync($"/Students/Details/{otherId}"));
    }

    [Fact(DisplayName = "17 Student cannot delete through a direct POST, even with a valid antiforgery token")]
    public async Task Student_CannotDeleteViaDirectPost()
    {
        var (attacker, _, _) = await StudentAsync("Mallory", "Student");
        var (_, _, victimId) = await StudentAsync("Victim", "Student");

        // The token is genuine: it comes from a page the student may open.
        var token = await attacker.GetAntiforgeryTokenAsync("/Students");
        var response = await attacker.PostAsync($"/Students/Delete/{victimId}",
            new FormUrlEncodedContent([new("__RequestVerificationToken", token)]));

        // Rejected by role authorization: redirect to the Access Denied page (not to Login, not 400).
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/AccessDenied", response.LocationPath());
        var denied = await attacker.GetAsync(response.LocationPath());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        // The victim's account is unchanged.
        Assert.NotNull(await factory.FindUserByIdAsync(victimId));

        // The same token is accepted by an endpoint the student IS allowed to use, so authorization was the reason.
        var allowed = await attacker.PostAsync("/Profile/Edit", new FormUrlEncodedContent(
        [
            new("FirstName", "Mallory"), new("LastName", "Student"), new("__RequestVerificationToken", token)
        ]));
        Assert.Equal(HttpStatusCode.Redirect, allowed.StatusCode);
        Assert.Equal("/Profile", allowed.LocationPath());
    }

    [Theory(DisplayName = "18 Student cannot open Admin pages")]
    [InlineData("/Admin")]
    [InlineData("/Admin/Index")]
    [InlineData("/Admin/Roles")]
    public async Task Student_CannotAccessAdminPages(string url)
    {
        var (client, _, _) = await StudentAsync();

        var response = await client.GetAsync(url);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal($"/Account/AccessDenied?ReturnUrl={Uri.EscapeDataString(url)}", response.LocationPath());

        var denied = await client.GetAsync(response.LocationPath());
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        var html = await denied.Content.ReadAsStringAsync();
        Assert.Contains(Texts.Get("AccessDenied.Title"), html);
        Assert.Contains(Texts.Get("AccessDenied.Text", "kk-KZ", Texts.Get("Role.Student")), html);
    }

    [Fact(DisplayName = "Student may view another student's details")]
    public async Task Student_CanViewDetails()
    {
        var (client, _, _) = await StudentAsync();
        var (_, _, otherId) = await StudentAsync("Visible", "Classmate");

        var html = await client.GetHtmlAsync($"/Students/Details/{otherId}");
        Assert.Contains("Visible Classmate", html);
    }

    // ------------------------------------------------------------------ Admin

    [Fact(DisplayName = "19 Admin can open the directory and sees Delete controls")]
    public async Task Admin_CanAccessDirectory()
    {
        await StudentAsync("Listed", "Student");
        var admin = await AdminAsync();

        var document = PageText.Parse(await admin.GetHtmlAsync("/Students"));

        Assert.Contains(Texts.Get("Students.TitleAdmin"), document.QuerySelector("h1")!.TextContent);
        Assert.NotEmpty(document.QuerySelectorAll("form[action*='/Students/Delete'] [data-testid=delete-student]"));
    }

    [Fact(DisplayName = "Admin can open the Admin dashboard and Roles page; /Dashboard redirects to it")]
    public async Task Admin_CanAccessAdminPages()
    {
        var admin = await AdminAsync();

        Assert.Contains(Texts.Get("Admin.Stat.TotalUsers"), await admin.GetHtmlAsync("/Admin"));
        Assert.Contains(Texts.Get("Roles.Matrix.Title"), await admin.GetHtmlAsync("/Admin/Roles"));
        var dashboard = await admin.GetAsync("/Dashboard");
        Assert.Equal("/Admin", dashboard.LocationPath());
    }

    [Fact(DisplayName = "20 Admin can delete a Student and the account is removed from the database")]
    public async Task Admin_CanDeleteStudent()
    {
        var (_, _, studentId) = await StudentAsync("Delete", "Me");
        var admin = await AdminAsync();

        var response = await DeleteAsync(admin, studentId);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Students", response.LocationPath());
        Assert.Null(await factory.FindUserByIdAsync(studentId));
        Assert.Contains(Texts.Get("Students.Delete.Success", "kk-KZ", "Delete Me"), await admin.GetHtmlAsync("/Students"));
    }

    [Fact(DisplayName = "21 Admin cannot delete another Admin")]
    public async Task Admin_CannotDeleteAdmin()
    {
        var otherAdmin = await factory.CreateUserAsync(UniqueEmail("admin2"), StrongPassword, TestRoles.Admin, "Second", "Admin");
        var admin = await AdminAsync();

        var response = await DeleteAsync(admin, otherAdmin.Id);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(await factory.FindUserByIdAsync(otherAdmin.Id));
        Assert.Contains(Texts.Get("Students.Delete.OnlyStudents"), await admin.GetHtmlAsync("/Students"));
    }

    [Fact(DisplayName = "22 Admin cannot delete themselves through the student endpoint")]
    public async Task Admin_CannotDeleteSelf()
    {
        var self = await factory.FindUserByEmailAsync(TestWebApplicationFactory.AdminEmail);
        var admin = await AdminAsync();

        var response = await DeleteAsync(admin, self!.Id);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.NotNull(await factory.FindUserByIdAsync(self.Id));
        Assert.Contains(Texts.Get("Students.Delete.Self"), await admin.GetHtmlAsync("/Students"));
        Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync("/Admin")).StatusCode);
    }

    [Fact(DisplayName = "Deleting an unknown id is handled safely")]
    public async Task Admin_DeleteMissingUser_IsHandled()
    {
        var admin = await AdminAsync();

        var response = await DeleteAsync(admin, Guid.NewGuid().ToString());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains(Texts.Get("Students.Delete.NotFound"), await admin.GetHtmlAsync("/Students"));
    }

    [Fact(DisplayName = "23 Admin delete POST without antiforgery token is rejected")]
    public async Task Admin_DeleteWithoutToken_IsRejected()
    {
        var (_, _, studentId) = await StudentAsync("Token", "Missing");
        var admin = await AdminAsync();

        var response = await admin.PostAsync($"/Students/Delete/{studentId}", new FormUrlEncodedContent([]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull(await factory.FindUserByIdAsync(studentId));
    }

    [Fact(DisplayName = "GET on the delete endpoint never deletes")]
    public async Task DeleteViaGet_IsNotAllowed()
    {
        var (_, _, studentId) = await StudentAsync("Get", "Request");
        var admin = await AdminAsync();

        var response = await admin.GetAsync($"/Students/Delete/{studentId}");

        Assert.Contains(response.StatusCode, new[] { HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed });
        Assert.NotNull(await factory.FindUserByIdAsync(studentId));
    }

    [Fact(DisplayName = "After a deletion the admin returns to the same filtered list; external return URLs are ignored")]
    public async Task Delete_ReturnUrl_IsLocalOnly()
    {
        var (_, _, first) = await StudentAsync("Return", "Local");
        var (_, _, second) = await StudentAsync("Return", "External");
        var admin = await AdminAsync();

        var local = await admin.PostFormAsync($"/Students/Delete/{first}", new { returnUrl = "/Students?search=Return&sort=name&page=1" }, "/Students");
        Assert.Equal("/Students?search=Return&sort=name&page=1", local.LocationPath());

        var external = await admin.PostFormAsync($"/Students/Delete/{second}", new { returnUrl = "https://evil.example/Students?x=1" }, "/Students");
        Assert.Equal("/Students", external.LocationPath());
        Assert.Null(await factory.FindUserByIdAsync(second));
    }

    [Fact(DisplayName = "Admin accounts are not listed in the Student directory or details")]
    public async Task AdminsAreNotStudents()
    {
        var self = await factory.FindUserByEmailAsync(TestWebApplicationFactory.AdminEmail);
        var (client, _, _) = await StudentAsync();

        Assert.DoesNotContain(self!.Id, await client.GetHtmlAsync("/Students"));
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/Students/Details/{self.Id}")).StatusCode);
    }
}

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Data;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Tests.Infrastructure;

/// <summary>
/// Hosts the real application in memory with its own temporary SQLite file.
/// The developer's database is never touched. The environment is "Testing",
/// i.e. production-like: Secure cookies, exception handler, HSTS.
/// </summary>
public class TestWebApplicationFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@tests.local";
    public const string ThrowPath = "/__tests/throw";
    public const string SecretExceptionText = "SensitiveTestExceptionDetail-4711";

    // A fresh random administrator password for every test run (never hard-coded credentials).
    public static readonly string AdminPassword = $"Aa1!{Guid.NewGuid():N}";

    /// <summary>Every log message written by the application during the tests.</summary>
    public CapturingLoggerProvider Logs { get; } = new();

    public string DatabasePath { get; } =
        Path.Combine(Path.GetTempPath(), $"studentaccess-tests-{Guid.NewGuid():N}.db");

    public TestWebApplicationFactory()
    {
        // Tests talk HTTPS, like production, so Secure cookies are sent back.
        ClientOptions.BaseAddress = new Uri("https://localhost");
        ClientOptions.AllowAutoRedirect = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={DatabasePath}");
        builder.UseSetting("SeedAdmin:Email", AdminEmail);
        builder.UseSetting("SeedAdmin:Password", AdminPassword);
        builder.UseSetting("SeedAdmin:FirstName", "Dana");
        builder.UseSetting("SeedAdmin:LastName", "Nurlanova");

        builder.ConfigureLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddProvider(Logs);
            logging.SetMinimumLevel(LogLevel.Information);
        });

        builder.ConfigureServices(services =>
        {
            // An endpoint that throws, to prove the production error page hides exception details.
            services.AddTransient<IStartupFilter, ThrowingEndpointStartupFilter>();
        });
    }

    public HttpClient CreateBrowserClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false,
        HandleCookies = true
    });

    public async Task<T> WithServicesAsync<T>(Func<IServiceProvider, Task<T>> action)
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider);
    }

    public Task WithServicesAsync(Func<IServiceProvider, Task> action) =>
        WithServicesAsync(async sp => { await action(sp); return true; });

    public Task<ApplicationUser?> FindUserByEmailAsync(string email) =>
        WithServicesAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().FindByEmailAsync(email));

    public Task<ApplicationUser?> FindUserByIdAsync(string id) =>
        WithServicesAsync(sp => sp.GetRequiredService<UserManager<ApplicationUser>>().FindByIdAsync(id));

    public Task<IList<string>> GetRolesAsync(string email) => WithServicesAsync(async sp =>
    {
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await users.FindByEmailAsync(email) ?? throw new InvalidOperationException($"User {email} not found");
        return await users.GetRolesAsync(user);
    });

    /// <summary>Creates a user directly through UserManager (used for test fixtures such as a second admin).</summary>
    public Task<ApplicationUser> CreateUserAsync(string email, string password, string role, string firstName = "Test", string lastName = "User") =>
        WithServicesAsync(async sp =>
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser { UserName = email, Email = email, FirstName = firstName, LastName = lastName, CreatedAt = DateTime.UtcNow };
            var created = await users.CreateAsync(user, password);
            Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(e => e.Code)));
            var added = await users.AddToRoleAsync(user, role);
            Assert.True(added.Succeeded, string.Join(", ", added.Errors.Select(e => e.Code)));
            return user;
        });

    public Task SeedAgainAsync() => WithServicesAsync(sp => sp.GetRequiredService<IdentitySeeder>().SeedAsync());

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm", "-journal" })
        {
            try { File.Delete(DatabasePath + suffix); } catch (IOException) { /* best effort */ }
        }
    }

    private sealed class ThrowingEndpointStartupFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            // Runs after the application's pipeline (no MVC endpoint matches this path),
            // so the exception travels back through UseExceptionHandler.
            app.Map(ThrowPath, branch => branch.Run(_ => throw new InvalidOperationException(SecretExceptionText)));
        };
    }
}

public static class TestRoles
{
    public const string Admin = RoleNames.Admin;
    public const string Student = RoleNames.Student;
}

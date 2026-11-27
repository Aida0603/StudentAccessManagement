using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using StudentAccessManagement.Tests.Infrastructure;
using StudentAccessManagement.Web.Data;
using StudentAccessManagement.Web.Models;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Migrations, Identity tables and idempotent role seeding (scenario 27).</summary>
public class DatabaseAndSeedingTests(TestWebApplicationFactory factory) : IClassFixture<TestWebApplicationFactory>
{
    [Fact(DisplayName = "Migrations create every Identity table plus __EFMigrationsHistory")]
    public async Task Migrations_CreateIdentityTables()
    {
        _ = factory.CreateClient(); // starts the app, which applies migrations

        var (tables, applied, pending) = await factory.WithServicesAsync(async sp =>
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var names = await db.Database.SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type = 'table'").ToListAsync();
            return (names, (await db.Database.GetAppliedMigrationsAsync()).ToList(), (await db.Database.GetPendingMigrationsAsync()).ToList());
        });

        foreach (var table in new[] { "AspNetUsers", "AspNetRoles", "AspNetUserRoles", "AspNetUserClaims", "AspNetRoleClaims", "AspNetUserLogins", "AspNetUserTokens", "__EFMigrationsHistory" })
        {
            Assert.Contains(table, tables);
        }

        Assert.Contains(applied, m => m.EndsWith("_InitialCreate"));
        Assert.Empty(pending);
    }

    [Fact(DisplayName = "27 Running the seeder again creates no duplicate roles or admins")]
    public async Task Seeding_IsIdempotent()
    {
        _ = factory.CreateClient();

        await factory.SeedAgainAsync();
        await factory.SeedAgainAsync();

        var (roles, admins) = await factory.WithServicesAsync(async sp =>
        {
            var roleNames = await sp.GetRequiredService<RoleManager<IdentityRole>>().Roles.Select(r => r.Name!).ToListAsync();
            var adminUsers = await sp.GetRequiredService<UserManager<ApplicationUser>>().GetUsersInRoleAsync(TestRoles.Admin);
            return (roleNames, adminUsers);
        });

        Assert.Equal(["Admin", "Student"], roles.Order());
        Assert.Single(admins);
        Assert.Equal(TestWebApplicationFactory.AdminEmail, admins[0].Email);
    }
}

/// <summary>Factory without any SeedAdmin configuration.</summary>
public sealed class NoAdminConfigFactory : TestWebApplicationFactory
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseSetting("SeedAdmin:Email", "");
        builder.UseSetting("SeedAdmin:Password", "");
    }
}

public class MissingAdminConfigurationTests(NoAdminConfigFactory factory) : IClassFixture<NoAdminConfigFactory>
{
    [Fact(DisplayName = "Without SeedAdmin settings the roles are created but no default admin is invented")]
    public async Task NoConfiguration_NoAdmin()
    {
        _ = factory.CreateClient();

        var (roles, admins) = await factory.WithServicesAsync(async sp =>
            (await sp.GetRequiredService<RoleManager<IdentityRole>>().Roles.CountAsync(),
             await sp.GetRequiredService<UserManager<ApplicationUser>>().GetUsersInRoleAsync(TestRoles.Admin)));

        Assert.Equal(2, roles);
        Assert.Empty(admins);
        Assert.Null(await factory.FindUserByEmailAsync(TestWebApplicationFactory.AdminEmail));
        Assert.Contains(factory.Logs.Messages, m => m.Contains("no administrator account was seeded"));
    }

    [Fact(DisplayName = "An existing Student with the configured admin e-mail is NOT promoted to Admin")]
    public async Task ExistingStudent_IsNotPromoted()
    {
        _ = factory.CreateClient();
        var email = UniqueEmail("promote");
        await factory.CreateUserAsync(email, StrongPassword, TestRoles.Student);

        await factory.WithServicesAsync(async sp =>
        {
            var seeder = new IdentitySeeder(
                sp.GetRequiredService<RoleManager<IdentityRole>>(),
                sp.GetRequiredService<UserManager<ApplicationUser>>(),
                Options.Create(new SeedAdminOptions { Email = email, Password = "Another#Pass1" }),
                NullLogger<IdentitySeeder>.Instance);
            await seeder.SeedAsync();
        });

        Assert.Equal([TestRoles.Student], await factory.GetRolesAsync(email));
    }

    [Fact(DisplayName = "A weak configured admin password is rejected and no admin is created")]
    public async Task WeakSeedPassword_CreatesNoAdmin()
    {
        _ = factory.CreateClient();
        var email = UniqueEmail("weakadmin");

        await factory.WithServicesAsync(async sp =>
        {
            var seeder = new IdentitySeeder(
                sp.GetRequiredService<RoleManager<IdentityRole>>(),
                sp.GetRequiredService<UserManager<ApplicationUser>>(),
                Options.Create(new SeedAdminOptions { Email = email, Password = "weak" }),
                NullLogger<IdentitySeeder>.Instance);
            await seeder.SeedAsync();
        });

        Assert.Null(await factory.FindUserByEmailAsync(email));
    }
}

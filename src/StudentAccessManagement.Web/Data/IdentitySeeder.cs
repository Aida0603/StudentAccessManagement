using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.Data;

/// <summary>
/// Creates the Admin and Student roles and (optionally) the initial administrator.
/// Safe to run on every start-up: existing roles and users are never duplicated.
/// </summary>
public class IdentitySeeder(
    RoleManager<IdentityRole> roleManager,
    UserManager<ApplicationUser> userManager,
    IOptions<SeedAdminOptions> adminOptions,
    ILogger<IdentitySeeder> logger)
{
    public async Task SeedAsync()
    {
        await EnsureRolesAsync();
        await EnsureAdminAsync();
    }

    private async Task EnsureRolesAsync()
    {
        foreach (var roleName in RoleNames.All)
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            if (!result.Succeeded)
            {
                var codes = string.Join(", ", result.Errors.Select(e => e.Code));
                logger.LogError("Could not create role {Role}. Errors: {ErrorCodes}", roleName, codes);
                throw new InvalidOperationException($"Role '{roleName}' could not be created: {codes}");
            }

            logger.LogInformation("Role {Role} created", roleName);
        }
    }

    private async Task EnsureAdminAsync()
    {
        var options = adminOptions.Value;
        if (!options.IsConfigured)
        {
            // Never fall back to a hard-coded default administrator.
            logger.LogWarning(
                "SeedAdmin:Email / SeedAdmin:Password are not configured. Roles were created, " +
                "but no administrator account was seeded. See README > Admin configuration.");
            return;
        }

        var email = options.Email!.Trim();
        var existing = await userManager.FindByEmailAsync(email);
        if (existing is not null)
        {
            if (await userManager.IsInRoleAsync(existing, RoleNames.Admin))
            {
                logger.LogInformation("Administrator account already exists; nothing to seed");
            }
            else
            {
                // An ordinary account with the same e-mail is NOT silently promoted.
                logger.LogWarning(
                    "SeedAdmin:Email belongs to an existing non-admin account ({UserId}). " +
                    "It was not promoted to Admin. Configure a different e-mail address.", existing.Id);
            }

            return;
        }

        var admin = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = string.IsNullOrWhiteSpace(options.FirstName) ? "System" : options.FirstName.Trim(),
            LastName = string.IsNullOrWhiteSpace(options.LastName) ? "Administrator" : options.LastName.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        var createResult = await userManager.CreateAsync(admin, options.Password!);
        if (!createResult.Succeeded)
        {
            logger.LogError(
                "Seed administrator could not be created. Errors: {ErrorCodes}",
                string.Join(", ", createResult.Errors.Select(e => e.Code)));
            return;
        }

        var roleResult = await userManager.AddToRoleAsync(admin, RoleNames.Admin);
        if (!roleResult.Succeeded)
        {
            logger.LogError(
                "Seed administrator could not be added to the Admin role. Errors: {ErrorCodes}. The account was removed.",
                string.Join(", ", roleResult.Errors.Select(e => e.Code)));
            await userManager.DeleteAsync(admin);
            return;
        }

        logger.LogInformation("Seed administrator account created ({UserId})", admin.Id);
    }
}

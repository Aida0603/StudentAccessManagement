using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.Services;

/// <summary>
/// Adds the first and last name to the authentication cookie so the layout can
/// greet the user without an extra database query on every page.
/// Roles are added by the base class.
/// </summary>
public class AppClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>(userManager, roleManager, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(ClaimTypes.GivenName, user.FirstName));
        identity.AddClaim(new Claim(ClaimTypes.Surname, user.LastName));
        return identity;
    }
}

public static class ClaimsPrincipalExtensions
{
    public static string FirstName(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.GivenName) ?? string.Empty;

    public static string LastName(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Surname) ?? string.Empty;

    public static string FullName(this ClaimsPrincipal user)
    {
        var name = $"{user.FirstName()} {user.LastName()}".Trim();
        return name.Length > 0 ? name : user.Identity?.Name ?? string.Empty;
    }

    public static string Initials(this ClaimsPrincipal user) => ApplicationUser.BuildInitials(user.FirstName(), user.LastName());
}

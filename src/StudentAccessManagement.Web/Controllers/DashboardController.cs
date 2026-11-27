using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Models;
using StudentAccessManagement.Web.Services;
using StudentAccessManagement.Web.ViewModels.Dashboard;

namespace StudentAccessManagement.Web.Controllers;

[Authorize]
public class DashboardController(
    UserManager<ApplicationUser> userManager,
    StudentDirectoryService directory) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        // Administrators have their own dashboard with management statistics.
        if (User.IsInRole(RoleNames.Admin))
        {
            return RedirectToAction("Index", "Admin");
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var roles = await userManager.GetRolesAsync(user);
        return View(new StudentDashboardViewModel
        {
            FirstName = user.FirstName,
            FullName = user.FullName,
            Initials = user.Initials,
            Email = user.Email ?? string.Empty,
            RoleName = roles.FirstOrDefault() ?? string.Empty,
            CreatedAt = user.CreatedAt,
            LastLoginAt = user.LastLoginAt,
            StudentCount = await directory.CountStudentsAsync()
        });
    }
}

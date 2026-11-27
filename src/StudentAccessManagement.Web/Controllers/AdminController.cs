using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Models;
using StudentAccessManagement.Web.Services;
using StudentAccessManagement.Web.ViewModels.Admin;

namespace StudentAccessManagement.Web.Controllers;

/// <summary>Administrator-only pages. Every action requires the Admin role.</summary>
[Authorize(Roles = RoleNames.Admin)]
public class AdminController(
    UserManager<ApplicationUser> userManager,
    StudentDirectoryService directory) : Controller
{
    /// <summary>The single source of truth for the permission matrix shown in the UI.</summary>
    public static readonly IReadOnlyList<PermissionRow> PermissionMatrix =
    [
        new("Perm.Home", Guest: true, Student: true, Admin: true),
        new("Perm.Register", Guest: true, Student: false, Admin: false),
        new("Perm.Login", Guest: true, Student: false, Admin: false),
        new("Perm.Dashboard", Guest: false, Student: true, Admin: true),
        new("Perm.Directory", Guest: false, Student: true, Admin: true),
        new("Perm.Details", Guest: false, Student: true, Admin: true),
        new("Perm.Profile", Guest: false, Student: true, Admin: true),
        new("Perm.ChangePassword", Guest: false, Student: true, Admin: true),
        new("Perm.DeleteStudent", Guest: false, Student: false, Admin: true),
        new("Perm.AdminDashboard", Guest: false, Student: false, Admin: true),
        new("Perm.Roles", Guest: false, Student: false, Admin: true),
        new("Perm.Logout", Guest: false, Student: true, Admin: true)
    ];

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await userManager.GetUserAsync(User);
        return View(await directory.GetAdminDashboardAsync(user?.FirstName ?? string.Empty));
    }

    [HttpGet]
    public async Task<IActionResult> Roles()
    {
        var (admins, students) = await directory.CountRolesAsync();
        return View(new RolesViewModel
        {
            AdminCount = admins,
            StudentCount = students,
            Permissions = PermissionMatrix
        });
    }
}

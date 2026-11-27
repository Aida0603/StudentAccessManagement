using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Localization;
using StudentAccessManagement.Web.Models;
using StudentAccessManagement.Web.Services;
using StudentAccessManagement.Web.ViewModels.Students;

namespace StudentAccessManagement.Web.Controllers;

/// <summary>
/// Student directory. Every signed-in user (Student or Admin) may browse it;
/// only Admin may delete, which is enforced on the server by [Authorize(Roles = Admin)].
/// </summary>
[Authorize]
public class StudentsController(
    StudentDirectoryService directory,
    UserManager<ApplicationUser> userManager,
    IStringLocalizer<SharedResource> localizer,
    ILogger<StudentsController> logger) : Controller
{
    private bool IsAdmin => User.IsInRole(RoleNames.Admin);

    [HttpGet]
    public async Task<IActionResult> Index(string? search, string? sort, int page = 1)
    {
        var model = await directory.GetDirectoryAsync(search, sort, page, IsAdmin);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return NotFound();
        }

        var student = await directory.GetStudentAsync(id, IsAdmin);
        if (student is null)
        {
            return NotFound();
        }

        return View(new StudentDetailsViewModel
        {
            Student = student,
            IsAdmin = IsAdmin,
            IsCurrentUser = student.Id == userManager.GetUserId(User)
        });
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(string? id, string? returnUrl = null)
    {
        var adminId = userManager.GetUserId(User);

        var target = string.IsNullOrWhiteSpace(id) ? null : await userManager.FindByIdAsync(id);
        if (target is null)
        {
            logger.LogWarning("Admin {AdminId} tried to delete a user that does not exist", adminId);
            TempData.ToastError(localizer["Students.Delete.NotFound"]);
            return BackToDirectory(returnUrl);
        }

        if (target.Id == adminId)
        {
            logger.LogWarning("Admin {AdminId} tried to delete their own account via the student endpoint", adminId);
            TempData.ToastError(localizer["Students.Delete.Self"]);
            return BackToDirectory(returnUrl);
        }

        // Re-check the target's role on the server: only Student accounts may be removed here.
        if (await userManager.IsInRoleAsync(target, RoleNames.Admin)
            || !await userManager.IsInRoleAsync(target, RoleNames.Student))
        {
            logger.LogWarning("Admin {AdminId} tried to delete non-student account {TargetId}", adminId, target.Id);
            TempData.ToastError(localizer["Students.Delete.OnlyStudents"]);
            return BackToDirectory(returnUrl);
        }

        var fullName = target.FullName;
        var result = await userManager.DeleteAsync(target);
        if (!result.Succeeded)
        {
            logger.LogError("Deleting student {TargetId} failed: {ErrorCodes}", target.Id,
                string.Join(", ", result.Errors.Select(e => e.Code)));
            TempData.ToastError(localizer["Students.Delete.Failed"]);
            return BackToDirectory(returnUrl);
        }

        logger.LogInformation("Admin {AdminId} deleted student {TargetId}", adminId, target.Id);
        TempData.ToastSuccess(localizer["Students.Delete.Success", fullName]);
        return BackToDirectory(returnUrl);
    }

    /// <summary>Returns to the directory page the admin came from (same search/sort/page), local URLs only.</summary>
    private IActionResult BackToDirectory(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl)
            && Url.IsLocalUrl(returnUrl)
            && returnUrl.StartsWith("/Students?", StringComparison.OrdinalIgnoreCase))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction(nameof(Index));
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StudentAccessManagement.Web.Localization;
using StudentAccessManagement.Web.Models;
using StudentAccessManagement.Web.Services;
using StudentAccessManagement.Web.ViewModels.Profile;

namespace StudentAccessManagement.Web.Controllers;

[Authorize]
public class ProfileController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    IStringLocalizer<SharedResource> localizer,
    ILogger<ProfileController> logger) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        return View(await BuildProfileAsync(user, user.FirstName, user.LastName));
    }

    /// <summary>
    /// A failed save re-renders the form at /Profile/Edit; a GET there (for example after
    /// switching the language) simply returns to the profile page instead of a 404.
    /// </summary>
    [HttpGet]
    public IActionResult Edit() => RedirectToAction(nameof(Index));

    /// <summary>
    /// Binds ONLY EditProfileViewModel (first and last name). Extra posted fields
    /// such as Email, Role or LockoutEnd are ignored, so overposting is impossible.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(EditProfileViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), await BuildProfileAsync(user, model.FirstName, model.LastName));
        }

        user.FirstName = model.FirstName.Trim();
        user.LastName = model.LastName.Trim();

        var result = await userManager.UpdateAsync(user);
        if (!result.Succeeded)
        {
            logger.LogError("Profile update for {UserId} failed: {ErrorCodes}", user.Id,
                string.Join(", ", result.Errors.Select(e => e.Code)));
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(nameof(Index), await BuildProfileAsync(user, model.FirstName, model.LastName));
        }

        // Re-issue the cookie so the new name claims appear immediately in the layout.
        await signInManager.RefreshSignInAsync(user);
        logger.LogInformation("User {UserId} updated their profile", user.Id);
        TempData.ToastSuccess(localizer["Toast.ProfileUpdated"]);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return Challenge();
        }

        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded)
        {
            logger.LogInformation("Password change for {UserId} rejected: {ErrorCodes}", user.Id,
                string.Join(", ", result.Errors.Select(e => e.Code)));

            // Identity reports a wrong *current* password as PasswordMismatch.
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), localizer["Profile.CurrentPasswordIncorrect"]);
            }

            var policyErrors = result.Errors
                .Where(e => e.Code != nameof(IdentityErrorDescriber.PasswordMismatch))
                .Select(e => e.Description)
                .Distinct()
                .ToList();
            if (policyErrors.Count > 0)
            {
                // One combined message, because a field shows a single validation message.
                ModelState.AddModelError(nameof(model.NewPassword), string.Join(" ", policyErrors));
            }

            return View(model);
        }

        // The security stamp changed: re-issue the cookie so the user stays signed in.
        await signInManager.RefreshSignInAsync(user);
        logger.LogInformation("User {UserId} changed their password", user.Id);
        TempData.ToastSuccess(localizer["Toast.PasswordChanged"]);
        return RedirectToAction(nameof(Index));
    }

    private async Task<ProfileViewModel> BuildProfileAsync(ApplicationUser user, string firstName, string lastName) => new()
    {
        FirstName = firstName,
        LastName = lastName,
        Email = user.Email ?? string.Empty,
        FullName = user.FullName,
        Initials = user.Initials,
        Roles = (await userManager.GetRolesAsync(user)).ToList(),
        CreatedAt = user.CreatedAt,
        LastLoginAt = user.LastLoginAt
    };
}

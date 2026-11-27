using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Data;
using StudentAccessManagement.Web.Localization;
using StudentAccessManagement.Web.Models;
using StudentAccessManagement.Web.Services;
using StudentAccessManagement.Web.ViewModels.Account;

namespace StudentAccessManagement.Web.Controllers;

public class AccountController(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    AppDbContext db,
    IStringLocalizer<SharedResource> localizer,
    ILogger<AccountController> logger) : Controller
{
    private bool IsSignedIn => User.Identity?.IsAuthenticated == true;

    // ---------------------------------------------------------------- Register

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        if (IsSignedIn)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (IsSignedIn)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        // 1. Data Annotations validation (Required, EmailAddress, Compare, ...).
        if (!ModelState.IsValid)
        {
            logger.LogInformation("Registration rejected by model validation: {Fields}",
                string.Join(", ", ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key)));
            return View(model);
        }

        var email = model.Email.Trim();
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FirstName = model.FirstName.Trim(),
            LastName = model.LastName.Trim(),
            CreatedAt = DateTime.UtcNow
        };

        // 2. Report every problem in one go: duplicate e-mail (Identity also enforces
        //    RequireUniqueEmail) and the Identity password policy.
        if (await userManager.FindByEmailAsync(email) is not null)
        {
            ModelState.AddModelError(nameof(model.Email), localizer["Account.Register.EmailTaken"]);
        }

        var passwordErrors = new List<string>();
        foreach (var validator in userManager.PasswordValidators)
        {
            var check = await validator.ValidateAsync(userManager, user, model.Password);
            passwordErrors.AddRange(check.Errors.Select(e => e.Description));
        }

        if (passwordErrors.Count > 0)
        {
            ModelState.AddModelError(nameof(model.Password), string.Join(" ", passwordErrors.Distinct()));
        }

        if (!ModelState.IsValid)
        {
            logger.LogInformation("Registration rejected: {Fields}",
                string.Join(", ", ModelState.Where(e => e.Value?.Errors.Count > 0).Select(e => e.Key)));
            return View(model);
        }

        // 3. Create the user and assign the Student role in ONE transaction,
        //    so a failure never leaves an account without a role.
        await using (var transaction = await db.Database.BeginTransactionAsync())
        {
            var createResult = await userManager.CreateAsync(user, model.Password); // hashes the password
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync();
                db.ChangeTracker.Clear();
                logger.LogInformation("Registration rejected by Identity: {ErrorCodes}",
                    string.Join(", ", createResult.Errors.Select(e => e.Code)));
                AddIdentityErrors(createResult);
                return View(model);
            }

            // The role is decided by the server, never by the form.
            var roleResult = await userManager.AddToRoleAsync(user, RoleNames.Student);
            if (!roleResult.Succeeded)
            {
                await transaction.RollbackAsync();
                db.ChangeTracker.Clear();
                logger.LogError("Student role could not be assigned; registration rolled back: {ErrorCodes}",
                    string.Join(", ", roleResult.Errors.Select(e => e.Code)));
                ModelState.AddModelError(string.Empty, localizer["Account.Register.Failed"]);
                return View(model);
            }

            await transaction.CommitAsync();
        }

        logger.LogInformation("New student account registered ({UserId})", user.Id);

        await signInManager.SignInAsync(user, isPersistent: false);
        user.LastLoginAt = DateTime.UtcNow;
        await userManager.UpdateAsync(user);

        TempData.ToastSuccess(localizer["Toast.Registered", user.FirstName]);
        return RedirectToAction("Index", "Dashboard");
    }

    // ------------------------------------------------------------------- Login

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        if (IsSignedIn)
        {
            return RedirectToLocal(returnUrl);
        }

        // The hidden ReturnUrl field must render the sanitized value, not the raw query string value.
        ModelState.Clear();
        return View(new LoginViewModel { ReturnUrl = Url.IsLocalUrl(returnUrl) ? returnUrl : null });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!Url.IsLocalUrl(model.ReturnUrl))
        {
            model.ReturnUrl = null; // open-redirect protection
            ModelState.Remove(nameof(model.ReturnUrl));
        }

        if (IsSignedIn)
        {
            return RedirectToLocal(model.ReturnUrl);
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var result = await signInManager.PasswordSignInAsync(email, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            var user = await userManager.FindByNameAsync(email);
            if (user is not null)
            {
                user.LastLoginAt = DateTime.UtcNow;
                await userManager.UpdateAsync(user);
                logger.LogInformation("User {UserId} signed in", user.Id);
            }

            return RedirectToLocal(model.ReturnUrl);
        }

        // One message for "unknown e-mail", "wrong password" and "locked out". Only existing accounts can be
        // locked, so a separate lockout message would reveal which e-mail addresses are registered.
        if (result.IsLockedOut)
        {
            logger.LogWarning("Sign-in refused: account is locked out");
        }
        else
        {
            logger.LogInformation("Failed sign-in attempt");
        }

        ModelState.AddModelError(string.Empty, localizer["Account.Login.Invalid"]);
        return View(model);
    }

    // ------------------------------------------------------------------ Logout

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        var userId = userManager.GetUserId(User);
        await signInManager.SignOutAsync();
        logger.LogInformation("User {UserId} signed out", userId);

        TempData.ToastInfo(localizer["Toast.SignedOut"]);
        return RedirectToAction("Index", "Home");
    }

    // ----------------------------------------------------------- Access denied

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied(string? returnUrl = null)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;

        var roles = RoleNames.All.Where(User.IsInRole).ToList();
        return View(new AccessDeniedViewModel
        {
            RequestedPath = Url.IsLocalUrl(returnUrl) ? returnUrl : null,
            CurrentRoles = roles
        });
    }

    // ----------------------------------------------------------------- Helpers

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Dashboard");
    }

    private void AddIdentityErrors(IdentityResult result)
    {
        var errors = result.Errors
            // Duplicate user name = duplicate e-mail here, because the e-mail is the user name.
            .Where(e => !(e.Code == nameof(IdentityErrorDescriber.DuplicateUserName)
                          && result.Errors.Any(x => x.Code == nameof(IdentityErrorDescriber.DuplicateEmail))))
            .DistinctBy(e => e.Description);

        var byField = errors.GroupBy(error => error.Code switch
        {
            nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)
                or nameof(IdentityErrorDescriber.InvalidEmail) or nameof(IdentityErrorDescriber.InvalidUserName)
                => nameof(RegisterViewModel.Email),
            _ when error.Code.StartsWith("Password", StringComparison.Ordinal) => nameof(RegisterViewModel.Password),
            _ => string.Empty
        });

        foreach (var field in byField)
        {
            // A field shows a single message, so all rules broken at once are combined into it.
            ModelState.AddModelError(field.Key, string.Join(" ", field.Select(e => e.Description)));
        }
    }
}

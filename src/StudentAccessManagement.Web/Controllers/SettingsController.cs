using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using StudentAccessManagement.Web.Localization;

namespace StudentAccessManagement.Web.Controllers;

[AllowAnonymous]
public class SettingsController : Controller
{
    /// <summary>
    /// Stores the chosen UI language in the standard ASP.NET Core culture cookie
    /// and returns the user to the page they were on (local URLs only).
    /// The theme (Light/Dark/System) is a client preference kept in localStorage.
    /// </summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult SetLanguage(string? culture, string? returnUrl)
    {
        if (CultureConfig.IsSupported(culture))
        {
            var option = CultureConfig.Languages.First(l => l.Culture.Equals(culture, StringComparison.OrdinalIgnoreCase));
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(option.Culture)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    IsEssential = true,
                    HttpOnly = true,
                    SameSite = SameSiteMode.Lax,
                    Secure = Request.IsHttps
                });
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
        {
            return LocalRedirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }
}

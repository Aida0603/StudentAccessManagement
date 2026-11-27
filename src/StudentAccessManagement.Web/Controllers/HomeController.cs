using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.Controllers;

[AllowAnonymous]
public class HomeController : Controller
{
    [HttpGet]
    public IActionResult Index() => View();

    /// <summary>
    /// Friendly error pages: 404 and other status codes are re-executed here by
    /// UseStatusCodePagesWithReExecute, unhandled exceptions by UseExceptionHandler
    /// (Production only). No exception details are ever shown here.
    /// </summary>
    [Route("Error/{statusCode:int}")]
    [IgnoreAntiforgeryToken] // the original request may have been a POST
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error(int statusCode)
    {
        if (statusCode is < 400 or > 599)
        {
            statusCode = 500;
        }

        Response.StatusCode = statusCode;
        return View("Error", new ErrorViewModel
        {
            StatusCode = statusCode,
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
        });
    }
}

using System.ComponentModel.DataAnnotations;

namespace StudentAccessManagement.Web.ViewModels.Account;

public class LoginViewModel
{
    [Required(ErrorMessage = "Validation.Required")]
    [EmailAddress(ErrorMessage = "Validation.Email")]
    [DataType(DataType.EmailAddress)]
    [Display(Name = "Field.Email", Prompt = "Placeholder.Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [DataType(DataType.Password)]
    [Display(Name = "Field.Password", Prompt = "Placeholder.LoginPassword")]
    public string Password { get; set; } = string.Empty;

    // MVC adds an implicit [Required] to every non-nullable value type, with an English message.
    // Declaring it explicitly makes the (client-side) message localized like all others.
    [Required(ErrorMessage = "Validation.Required")]
    [Display(Name = "Field.RememberMe")]
    public bool RememberMe { get; set; }

    /// <summary>Local page to return to after sign-in. Validated with Url.IsLocalUrl.</summary>
    public string? ReturnUrl { get; set; }
}

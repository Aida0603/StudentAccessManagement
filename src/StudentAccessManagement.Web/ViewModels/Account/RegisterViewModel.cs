using System.ComponentModel.DataAnnotations;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.ViewModels.Account;

/// <summary>
/// Public registration form. There is intentionally NO Role property:
/// the Student role is always assigned on the server.
/// Error messages and display names are resource keys (see SharedResource.*.resx).
/// </summary>
public class RegisterViewModel
{
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(ApplicationUser.NameMaxLength, MinimumLength = 2, ErrorMessage = "Validation.StringLengthRange")]
    [Display(Name = "Field.FirstName", Prompt = "Placeholder.FirstName")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(ApplicationUser.NameMaxLength, MinimumLength = 2, ErrorMessage = "Validation.StringLengthRange")]
    [Display(Name = "Field.LastName", Prompt = "Placeholder.LastName")]
    public string LastName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [EmailAddress(ErrorMessage = "Validation.Email")]
    [StringLength(256, ErrorMessage = "Validation.StringLengthMax")]
    [DataType(DataType.EmailAddress)]
    [Display(Name = "Field.Email", Prompt = "Placeholder.Email")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Validation.StringLengthRange")]
    [DataType(DataType.Password)]
    [Display(Name = "Field.Password", Prompt = "Placeholder.Password")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Validation.PasswordsDoNotMatch")]
    [Display(Name = "Field.ConfirmPassword", Prompt = "Placeholder.ConfirmPassword")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

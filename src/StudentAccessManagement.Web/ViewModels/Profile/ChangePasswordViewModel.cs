using System.ComponentModel.DataAnnotations;

namespace StudentAccessManagement.Web.ViewModels.Profile;

public class ChangePasswordViewModel
{
    [Required(ErrorMessage = "Validation.Required")]
    [DataType(DataType.Password)]
    [Display(Name = "Field.CurrentPassword", Prompt = "Placeholder.CurrentPassword")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "Validation.StringLengthRange")]
    [DataType(DataType.Password)]
    [Display(Name = "Field.NewPassword", Prompt = "Placeholder.Password")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [DataType(DataType.Password)]
    [Compare(nameof(NewPassword), ErrorMessage = "Validation.PasswordsDoNotMatch")]
    [Display(Name = "Field.ConfirmNewPassword", Prompt = "Placeholder.ConfirmPassword")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

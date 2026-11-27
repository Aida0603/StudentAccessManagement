using System.ComponentModel.DataAnnotations;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.ViewModels.Profile;

/// <summary>
/// The ONLY fields a user may change on their profile. Because e-mail, roles,
/// lockout and other security fields are not part of this model, they cannot
/// be changed by overposting extra form fields.
/// </summary>
public class EditProfileViewModel
{
    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(ApplicationUser.NameMaxLength, MinimumLength = 2, ErrorMessage = "Validation.StringLengthRange")]
    [Display(Name = "Field.FirstName", Prompt = "Placeholder.FirstName")]
    public string FirstName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Validation.Required")]
    [StringLength(ApplicationUser.NameMaxLength, MinimumLength = 2, ErrorMessage = "Validation.StringLengthRange")]
    [Display(Name = "Field.LastName", Prompt = "Placeholder.LastName")]
    public string LastName { get; set; } = string.Empty;
}

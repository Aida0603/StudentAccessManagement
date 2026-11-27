namespace StudentAccessManagement.Web.ViewModels.Profile;

/// <summary>Read-only profile information plus the editable name fields.</summary>
public class ProfileViewModel : EditProfileViewModel
{
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Initials { get; set; } = string.Empty;
    public IReadOnlyList<string> Roles { get; set; } = [];
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

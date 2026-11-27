using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.ViewModels.Students;

public class StudentListItemViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }

    // Management information: only filled for administrators.
    public string? Email { get; set; }
    public DateTime? LastLoginAt { get; set; }
    public bool IsLockedOut { get; set; }

    public string FullName => $"{FirstName} {LastName}".Trim();
    public string Initials => ApplicationUser.BuildInitials(FirstName, LastName);
}

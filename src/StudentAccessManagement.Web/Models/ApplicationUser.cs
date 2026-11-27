using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace StudentAccessManagement.Web.Models;

/// <summary>
/// Application user stored in AspNetUsers. Extends the built-in IdentityUser
/// (Id, UserName, Email, PasswordHash, SecurityStamp, Lockout fields, ...).
/// </summary>
public class ApplicationUser : IdentityUser
{
    public const int NameMaxLength = 50;

    [PersonalData]
    [MaxLength(NameMaxLength)]
    public string FirstName { get; set; } = string.Empty;

    [PersonalData]
    [MaxLength(NameMaxLength)]
    public string LastName { get; set; } = string.Empty;

    /// <summary>Registration time in UTC.</summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Time of the most recent successful sign-in in UTC.</summary>
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// Upper-cased "FirstName LastName". It is maintained automatically by
    /// <see cref="Data.AppDbContext"/> and allows case-insensitive search for
    /// Kazakh and Russian letters (SQLite's LIKE/lower() only handle ASCII).
    /// </summary>
    [MaxLength(NameMaxLength * 2 + 1)]
    public string NormalizedFullName { get; set; } = string.Empty;

    [NotMapped]
    public string FullName => $"{FirstName} {LastName}".Trim();

    [NotMapped]
    public string Initials => BuildInitials(FirstName, LastName);

    public static string BuildInitials(string? firstName, string? lastName)
    {
        var first = string.IsNullOrWhiteSpace(firstName) ? string.Empty : firstName.Trim()[..1];
        var last = string.IsNullOrWhiteSpace(lastName) ? string.Empty : lastName.Trim()[..1];
        var initials = (first + last).ToUpperInvariant();
        return initials.Length == 0 ? "?" : initials;
    }

    public static string NormalizeFullName(string? firstName, string? lastName) =>
        $"{firstName?.Trim()} {lastName?.Trim()}".Trim().ToUpperInvariant();
}

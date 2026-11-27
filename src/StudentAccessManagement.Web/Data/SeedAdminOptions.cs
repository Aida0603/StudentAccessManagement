namespace StudentAccessManagement.Web.Data;

/// <summary>
/// Initial administrator settings. Values must come from User Secrets or
/// environment variables (SeedAdmin__Email, SeedAdmin__Password, ...).
/// They are intentionally absent from appsettings.json.
/// </summary>
public class SeedAdminOptions
{
    public const string SectionName = "SeedAdmin";

    public string? Email { get; set; }

    public string? Password { get; set; }

    public string? FirstName { get; set; }

    public string? LastName { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Email) && !string.IsNullOrWhiteSpace(Password);
}

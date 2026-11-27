namespace StudentAccessManagement.Web.Constants;

/// <summary>
/// Technical role names stored in the AspNetRoles table.
/// These values never change; only their display labels are localized.
/// </summary>
public static class RoleNames
{
    public const string Admin = "Admin";
    public const string Student = "Student";

    public static readonly IReadOnlyList<string> All = [Admin, Student];
}

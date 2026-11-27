namespace StudentAccessManagement.Web.ViewModels.Admin;

public class RolesViewModel
{
    public int AdminCount { get; set; }
    public int StudentCount { get; set; }
    public IReadOnlyList<PermissionRow> Permissions { get; set; } = [];
}

/// <summary>One row of the permission matrix. ResourceKey is a localization key.</summary>
public record PermissionRow(string ResourceKey, bool Guest, bool Student, bool Admin);

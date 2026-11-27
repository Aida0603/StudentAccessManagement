namespace StudentAccessManagement.Web.ViewModels.Account;

public class AccessDeniedViewModel
{
    /// <summary>The local path that was refused (only set when it is a local URL).</summary>
    public string? RequestedPath { get; set; }

    public IReadOnlyList<string> CurrentRoles { get; set; } = [];
}

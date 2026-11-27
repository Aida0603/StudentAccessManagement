namespace StudentAccessManagement.Web.Models;

/// <summary>Data for the shared _PageHeader partial (all strings already localized).</summary>
public record PageHeaderModel(string Title, string? Subtitle = null, string? Eyebrow = null, string? Role = null);

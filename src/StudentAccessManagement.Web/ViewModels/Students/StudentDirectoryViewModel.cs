namespace StudentAccessManagement.Web.ViewModels.Students;

public class StudentDirectoryViewModel
{
    public const int PageSize = 10;

    public IReadOnlyList<StudentListItemViewModel> Students { get; set; } = [];
    public string? Search { get; set; }
    public string Sort { get; set; } = StudentSort.NameAsc;
    public int Page { get; set; } = 1;
    public int TotalPages { get; set; } = 1;

    /// <summary>Students matching the current search.</summary>
    public int TotalCount { get; set; }

    /// <summary>All students, before the search filter is applied.</summary>
    public int AllStudentsCount { get; set; }

    public bool IsAdmin { get; set; }
    public int FirstItemNumber => TotalCount == 0 ? 0 : (Page - 1) * PageSize + 1;
    public int LastItemNumber => Math.Min(Page * PageSize, TotalCount);
    public bool HasPreviousPage => Page > 1;
    public bool HasNextPage => Page < TotalPages;
}

public static class StudentSort
{
    public const string NameAsc = "name";
    public const string NameDesc = "name_desc";
    public const string JoinedAsc = "joined";
    public const string JoinedDesc = "joined_desc";

    public static readonly string[] All = [NameAsc, NameDesc, JoinedAsc, JoinedDesc];

    public static string Normalize(string? sort) =>
        sort is not null && All.Contains(sort) ? sort : NameAsc;
}

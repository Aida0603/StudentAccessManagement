using StudentAccessManagement.Web.ViewModels.Students;

namespace StudentAccessManagement.Web.ViewModels.Dashboard;

public class AdminDashboardViewModel
{
    public string FirstName { get; set; } = string.Empty;
    public int TotalUsers { get; set; }
    public int TotalStudents { get; set; }
    public int TotalAdmins { get; set; }
    public int RecentRegistrations { get; set; }
    public int RecentDays { get; set; }
    public int LockedAccounts { get; set; }
    public IReadOnlyList<StudentListItemViewModel> RecentStudents { get; set; } = [];
    public IReadOnlyList<RegistrationChartPoint> Chart { get; set; } = [];
    public bool HasChartData => Chart.Any(p => p.Count > 0);
    public int ChartMax => Chart.Count == 0 ? 0 : Chart.Max(p => p.Count);
}

public record RegistrationChartPoint(DateOnly Day, int Count);

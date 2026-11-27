using Microsoft.EntityFrameworkCore;
using StudentAccessManagement.Web.Constants;
using StudentAccessManagement.Web.Data;
using StudentAccessManagement.Web.Models;
using StudentAccessManagement.Web.ViewModels.Dashboard;
using StudentAccessManagement.Web.ViewModels.Students;

namespace StudentAccessManagement.Web.Services;

/// <summary>
/// Read-only queries for the student directory and dashboards.
/// All queries are LINQ (translated to parameterized SQL by EF Core).
/// </summary>
public class StudentDirectoryService(AppDbContext db, TimeProvider clock)
{
    private static readonly string StudentRole = RoleNames.Student.ToUpperInvariant();
    private static readonly string AdminRole = RoleNames.Admin.ToUpperInvariant();

    /// <summary>Users that have the Student role and are not administrators.</summary>
    private IQueryable<ApplicationUser> StudentsQuery()
    {
        var studentRoleIds = db.Roles.Where(r => r.NormalizedName == StudentRole).Select(r => r.Id);
        var adminRoleIds = db.Roles.Where(r => r.NormalizedName == AdminRole).Select(r => r.Id);

        return db.Users.AsNoTracking().Where(u =>
            db.UserRoles.Any(ur => ur.UserId == u.Id && studentRoleIds.Contains(ur.RoleId)) &&
            !db.UserRoles.Any(ur => ur.UserId == u.Id && adminRoleIds.Contains(ur.RoleId)));
    }

    private IQueryable<ApplicationUser> UsersInRole(string normalizedRole)
    {
        var roleIds = db.Roles.Where(r => r.NormalizedName == normalizedRole).Select(r => r.Id);
        return db.Users.AsNoTracking().Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && roleIds.Contains(ur.RoleId)));
    }

    public Task<int> CountStudentsAsync() => StudentsQuery().CountAsync();

    public async Task<StudentDirectoryViewModel> GetDirectoryAsync(string? search, string? sort, int page, bool isAdmin)
    {
        sort = StudentSort.Normalize(sort);
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (search is { Length: > 100 })
        {
            search = search[..100];
        }

        var allCount = await StudentsQuery().CountAsync();
        var query = StudentsQuery();

        if (search is not null)
        {
            // ToUpperInvariant matches the stored NormalizedFullName / NormalizedEmail,
            // which makes the search case-insensitive for Cyrillic letters as well.
            var term = search.ToUpperInvariant();
            query = isAdmin
                ? query.Where(u => u.NormalizedFullName.Contains(term) || u.NormalizedEmail!.Contains(term))
                : query.Where(u => u.NormalizedFullName.Contains(term));
        }

        // Names are compared with a culture-aware collation (see SqliteCollationInterceptor).
        const string collation = SqliteCollationInterceptor.CollationName;
        query = sort switch
        {
            StudentSort.NameDesc => query
                .OrderByDescending(u => EF.Functions.Collate(u.LastName, collation))
                .ThenByDescending(u => EF.Functions.Collate(u.FirstName, collation)),
            StudentSort.JoinedAsc => query.OrderBy(u => u.CreatedAt).ThenBy(u => EF.Functions.Collate(u.LastName, collation)),
            StudentSort.JoinedDesc => query.OrderByDescending(u => u.CreatedAt).ThenBy(u => EF.Functions.Collate(u.LastName, collation)),
            _ => query
                .OrderBy(u => EF.Functions.Collate(u.LastName, collation))
                .ThenBy(u => EF.Functions.Collate(u.FirstName, collation))
        };

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)StudentDirectoryViewModel.PageSize));
        page = Math.Clamp(page, 1, totalPages);

        var students = await Project(query
                .Skip((page - 1) * StudentDirectoryViewModel.PageSize)
                .Take(StudentDirectoryViewModel.PageSize), isAdmin);

        return new StudentDirectoryViewModel
        {
            Students = students,
            Search = search,
            Sort = sort,
            Page = page,
            TotalPages = totalPages,
            TotalCount = totalCount,
            AllStudentsCount = allCount,
            IsAdmin = isAdmin
        };
    }

    public async Task<StudentListItemViewModel?> GetStudentAsync(string id, bool isAdmin)
    {
        var list = await Project(StudentsQuery().Where(u => u.Id == id), isAdmin);
        return list.FirstOrDefault();
    }

    public async Task<AdminDashboardViewModel> GetAdminDashboardAsync(string firstName, int recentDays = 7, int chartDays = 14)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var recentSince = now.AddDays(-recentDays);

        // The chart uses local calendar days, from (today - chartDays + 1) to today.
        var today = DateOnly.FromDateTime(now.ToLocalTime());
        var firstDay = today.AddDays(-(chartDays - 1));
        var chartSinceUtc = firstDay.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();

        var chartDates = await StudentsQuery()
            .Where(u => u.CreatedAt >= chartSinceUtc)
            .Select(u => u.CreatedAt)
            .ToListAsync();

        var perDay = chartDates
            .GroupBy(d => DateOnly.FromDateTime(d.ToLocalTime()))
            .ToDictionary(g => g.Key, g => g.Count());

        var chart = Enumerable.Range(0, chartDays)
            .Select(i => firstDay.AddDays(i))
            .Select(day => new RegistrationChartPoint(day, perDay.GetValueOrDefault(day)))
            .ToList();

        // SQLite cannot compare DateTimeOffset values in SQL, so lockout is evaluated in memory.
        var lockoutEnds = await db.Users.AsNoTracking()
            .Where(u => u.LockoutEnd != null)
            .Select(u => u.LockoutEnd)
            .ToListAsync();
        var nowOffset = clock.GetUtcNow();

        var recentStudents = await Project(StudentsQuery().OrderByDescending(u => u.CreatedAt).Take(5), isAdmin: true);

        return new AdminDashboardViewModel
        {
            FirstName = firstName,
            TotalUsers = await db.Users.CountAsync(),
            TotalStudents = await StudentsQuery().CountAsync(),
            TotalAdmins = await UsersInRole(AdminRole).CountAsync(),
            RecentDays = recentDays,
            RecentRegistrations = await StudentsQuery().CountAsync(u => u.CreatedAt >= recentSince),
            LockedAccounts = lockoutEnds.Count(end => end > nowOffset),
            RecentStudents = recentStudents,
            Chart = chart
        };
    }

    public async Task<(int Admins, int Students)> CountRolesAsync() =>
        (await UsersInRole(AdminRole).CountAsync(), await UsersInRole(StudentRole).CountAsync());

    private async Task<List<StudentListItemViewModel>> Project(IQueryable<ApplicationUser> query, bool isAdmin)
    {
        var rows = await query.Select(u => new
        {
            u.Id,
            u.FirstName,
            u.LastName,
            u.CreatedAt,
            u.Email,
            u.LastLoginAt,
            u.LockoutEnd
        }).ToListAsync();

        var now = clock.GetUtcNow();
        return rows.Select(r => new StudentListItemViewModel
        {
            Id = r.Id,
            FirstName = r.FirstName,
            LastName = r.LastName,
            CreatedAt = r.CreatedAt,
            // Other students only see the name, role and registration date.
            Email = isAdmin ? r.Email : null,
            LastLoginAt = isAdmin ? r.LastLoginAt : null,
            IsLockedOut = isAdmin && r.LockoutEnd > now
        }).ToList();
    }
}

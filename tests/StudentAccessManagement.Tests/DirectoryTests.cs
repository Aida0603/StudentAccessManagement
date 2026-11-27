using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StudentAccessManagement.Tests.Infrastructure;
using StudentAccessManagement.Web.Services;
using static StudentAccessManagement.Tests.Infrastructure.HttpClientExtensions;

namespace StudentAccessManagement.Tests;

/// <summary>Database with a known set of students for search, sorting and pagination.</summary>
public sealed class DirectoryFixture : IAsyncLifetime
{
    public TestWebApplicationFactory Factory { get; } = new();
    public HttpClient Student { get; private set; } = default!;
    public HttpClient Admin { get; private set; } = default!;

    // 23 fictional students + the signed-in reader = 24 students (3 pages of 10).
    public static readonly (string First, string Last)[] People =
    [
        ("Айгерім", "Сейітқали"), ("Нұрлан", "Әбенов"), ("Дина", "Жұмабаева"), ("Ерлан", "Сапаров"),
        ("Мадина", "Төлеуова"), ("Тимур", "Қасымов"), ("Әлия", "Нұрғалиева"), ("Санжар", "Омаров"),
        ("Жанар", "Беккали"), ("Арман", "Исаев"), ("Гүлназ", "Мұратова"), ("Данияр", "Ахметов"),
        ("Zarina", "Bekova"), ("Timur", "Alimov"), ("Aliya", "Nurgali"), ("Bauyrzhan", "Dauletov"),
        ("Kamila", "Yesenova"), ("Miras", "Zhanibekov"), ("Saule", "Karimova"), ("Olzhas", "Tulegenov"),
        ("Asel", "Mukanova"), ("Yerlan", "Abdrakhmanov"), ("Zhanar", "Ospanova")
    ];

    public async Task InitializeAsync()
    {
        foreach (var (first, last) in People)
        {
            await Factory.CreateUserAsync(UniqueEmail(), StrongPassword, TestRoles.Student, first, last);
        }

        Student = Factory.CreateBrowserClient();
        var readerEmail = UniqueEmail("reader");
        await Factory.CreateUserAsync(readerEmail, StrongPassword, TestRoles.Student, "Reader", "Wells");
        await Student.LoginAsync(readerEmail, StrongPassword);

        Admin = Factory.CreateBrowserClient();
        await Admin.LoginAsync(TestWebApplicationFactory.AdminEmail, TestWebApplicationFactory.AdminPassword);
    }

    public Task DisposeAsync()
    {
        Factory.Dispose();
        return Task.CompletedTask;
    }
}

/// <summary>Scenarios 31–33: search, sorting and pagination really work.</summary>
public class DirectoryTests(DirectoryFixture fixture) : IClassFixture<DirectoryFixture>
{
    private static List<string> Names(string html) =>
        PageText.Parse(html).QuerySelectorAll("tbody tr[data-student-id] .person-name").Select(e => e.TextContent.Trim()).ToList();

    [Fact(DisplayName = "31 Search finds students by name")]
    public async Task Search_ByName()
    {
        var names = Names(await fixture.Student.GetHtmlAsync("/Students?search=Zarina"));
        Assert.Equal(["Zarina Bekova"], names);
    }

    [Fact(DisplayName = "31b Search is case-insensitive for Kazakh letters")]
    public async Task Search_IsCaseInsensitiveForKazakh()
    {
        Assert.Equal(["Айгерім Сейітқали"], Names(await fixture.Student.GetHtmlAsync("/Students?search=" + Uri.EscapeDataString("айгерім"))));
        Assert.Equal(["Нұрлан Әбенов"], Names(await fixture.Student.GetHtmlAsync("/Students?search=" + Uri.EscapeDataString("ӘБЕНОВ"))));
    }

    [Fact(DisplayName = "31c A search without matches shows the localized empty state")]
    public async Task Search_NoResults()
    {
        var html = await fixture.Student.GetHtmlAsync("/Students?search=zzz-no-match");
        Assert.Empty(Names(html));
        Assert.Contains(Texts.Get("Students.NoResults.Title"), html);
    }

    [Fact(DisplayName = "31d Students cannot search by e-mail; administrators can")]
    public async Task Search_ByEmail_OnlyForAdmin()
    {
        Assert.Empty(Names(await fixture.Student.GetHtmlAsync("/Students?search=reader.")));
        Assert.Equal(["Reader Wells"], Names(await fixture.Admin.GetHtmlAsync("/Students?search=reader.")));
    }

    [Fact(DisplayName = "31e Search input containing SQL is treated as plain text")]
    public async Task Search_SqlInjection_IsHarmless()
    {
        var html = await fixture.Student.GetHtmlAsync("/Students?search=" + Uri.EscapeDataString("' OR 1=1 --"));
        Assert.Empty(Names(html));
        var count = await fixture.Factory.WithServicesAsync(sp => sp.GetRequiredService<StudentDirectoryService>().CountStudentsAsync());
        Assert.Equal(DirectoryFixture.People.Length + 1, count);
    }

    [Fact(DisplayName = "32 Sorting by last name ascending and descending")]
    public async Task Sorting_ByName()
    {
        var asc = Names(await fixture.Student.GetHtmlAsync("/Students?sort=name"));
        var desc = Names(await fixture.Student.GetHtmlAsync("/Students?sort=name_desc"));

        // The Kazakh collation orders Cyrillic names before Latin ones.
        Assert.Equal("Данияр Ахметов", asc[0]);
        Assert.Equal("Miras Zhanibekov", desc[0]);
        Assert.NotEqual(asc, desc);
    }

    [Fact(DisplayName = "32c Name sorting follows the Kazakh alphabet (Ә after А, Қ after К), not code points")]
    public async Task Sorting_FollowsKazakhAlphabet()
    {
        var all = new List<string>();
        for (var page = 1; page <= 3; page++)
        {
            all.AddRange(Names(await fixture.Student.GetHtmlAsync($"/Students?sort=name&page={page}")));
        }

        var cyrillic = all.Where(n => n.Any(c => c is >= 'Ѐ' and <= 'ӿ')).Select(n => n.Split(' ')[1]).ToList();
        Assert.Equal(
            ["Ахметов", "Әбенов", "Беккали", "Жұмабаева", "Исаев", "Қасымов", "Мұратова", "Нұрғалиева", "Омаров", "Сапаров", "Сейітқали", "Төлеуова"],
            cyrillic);
    }

    [Fact(DisplayName = "32b Sorting by registration date")]
    public async Task Sorting_ByJoined()
    {
        var newest = Names(await fixture.Student.GetHtmlAsync("/Students?sort=joined_desc"));
        var oldest = Names(await fixture.Student.GetHtmlAsync("/Students?sort=joined"));

        Assert.Equal("Reader Wells", newest[0]);
        Assert.Equal("Айгерім Сейітқали", oldest[0]);
    }

    [Fact(DisplayName = "33 Pagination shows 10 students per page and keeps the sort order")]
    public async Task Pagination_Works()
    {
        var total = DirectoryFixture.People.Length + 1; // 24
        var page1 = Names(await fixture.Student.GetHtmlAsync("/Students?sort=name&page=1"));
        var page2 = Names(await fixture.Student.GetHtmlAsync("/Students?sort=name&page=2"));
        var page3 = Names(await fixture.Student.GetHtmlAsync("/Students?sort=name&page=3"));

        Assert.Equal(10, page1.Count);
        Assert.Equal(10, page2.Count);
        Assert.Equal(total - 20, page3.Count);
        Assert.Empty(page1.Intersect(page2));
        Assert.Equal(total, page1.Concat(page2).Concat(page3).Distinct().Count());
    }

    [Fact(DisplayName = "33b Pagination text is localized and out-of-range pages are clamped")]
    public async Task Pagination_TextAndClamp()
    {
        var html = await fixture.Student.GetHtmlAsync("/Students?page=999&culture=en-US");
        Assert.Contains("Page 3 of 3", html);
        Assert.Equal(DirectoryFixture.People.Length + 1 - 20, Names(html).Count);

        var ru = await fixture.Student.GetHtmlAsync("/Students?page=2&culture=ru-RU");
        Assert.Contains("Страница 2 из 3", ru);
        Assert.Contains("Показаны 11–20 из 24", ru);

        var kk = await fixture.Student.GetHtmlAsync("/Students?page=2");
        Assert.Contains("Бет 2 / 3", kk);
    }

    [Fact(DisplayName = "Dashboard student count equals the number of Student accounts")]
    public async Task DashboardCount_IsReal()
    {
        var document = PageText.Parse(await fixture.Student.GetHtmlAsync("/Dashboard"));
        Assert.Equal((DirectoryFixture.People.Length + 1).ToString(), document.QuerySelector("[data-testid=student-count]")!.TextContent.Trim());
    }

    [Fact(DisplayName = "Admin dashboard statistics come from the database")]
    public async Task AdminDashboard_UsesRealStatistics()
    {
        var document = PageText.Parse(await fixture.Admin.GetHtmlAsync("/Admin"));
        var students = await fixture.Factory.WithServicesAsync(sp => sp.GetRequiredService<StudentDirectoryService>().CountStudentsAsync());
        var users = await fixture.Factory.WithServicesAsync(sp =>
            sp.GetRequiredService<StudentAccessManagement.Web.Data.AppDbContext>().Users.CountAsync());

        string Stat(string id) => document.QuerySelector($"[data-testid={id}] .stat-value")!.TextContent.Trim();
        Assert.Equal(users.ToString(), Stat("stat-total-users"));
        Assert.Equal(students.ToString(), Stat("stat-students"));
        Assert.Equal("1", Stat("stat-admins"));
        Assert.NotNull(document.QuerySelector("[data-testid=registration-chart]"));
    }
}

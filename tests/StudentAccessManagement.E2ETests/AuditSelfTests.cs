using StudentAccessManagement.E2ETests.Infrastructure;

namespace StudentAccessManagement.E2ETests;

/// <summary>Proves that the contrast and overflow audits really detect problems (they are not vacuous).</summary>
[Collection(AppCollection.Name)]
public class AuditSelfTests(AppServerFixture app)
{
    [Fact(DisplayName = "The contrast audit detects deliberately unreadable text")]
    public async Task ContrastAudit_DetectsLowContrast()
    {
        await using var context = await app.NewContextAsync();
        var page = await context.NewPageAsync();
        await page.GotoAsync("/");
        Assert.Empty(await page.ContrastIssuesAsync("main"));

        await page.EvaluateAsync("""
            () => { const p = document.createElement('p'); p.id = 'bad'; p.textContent = 'Barely visible text';
                    p.style.color = '#dddddd'; document.querySelector('main').appendChild(p); }
            """);

        var issues = await page.ContrastIssuesAsync("main");
        var issue = Assert.Single(issues);
        Assert.Equal("Barely visible text", issue.Text);
        Assert.True(issue.Ratio < 2);
    }

    [Fact(DisplayName = "The overflow audit detects content wider than the viewport")]
    public async Task OverflowAudit_DetectsOverflow()
    {
        await using var context = await app.NewContextAsync(width: 390, height: 844);
        var page = await context.NewPageAsync();
        await page.GotoAsync("/");
        Assert.Equal(0, await page.HorizontalOverflowAsync());

        await page.EvaluateAsync("() => { const d = document.createElement('div'); d.style.width = '900px'; d.style.height = '10px'; document.querySelector('main').appendChild(d); }");

        Assert.True(await page.HorizontalOverflowAsync() > 0);
    }
}

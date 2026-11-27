using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace StudentAccessManagement.Web.Data;

public static class DatabaseInitializer
{
    /// <summary>
    /// Makes a relative SQLite "Data Source" relative to the content root
    /// (the project folder) instead of the current working directory.
    /// </summary>
    public static string ResolveSqliteConnectionString(string connectionString, string contentRootPath)
    {
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (!string.IsNullOrWhiteSpace(builder.DataSource)
            && builder.DataSource != ":memory:"
            && !Path.IsPathRooted(builder.DataSource))
        {
            builder.DataSource = Path.Combine(contentRootPath, builder.DataSource);
        }

        return builder.ToString();
    }

    /// <summary>
    /// Applies pending EF Core migrations (never EnsureCreated) and seeds roles.
    /// </summary>
    public static async Task InitializeDatabaseAsync(this WebApplication app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));

        if (app.Configuration.GetValue("Database:ApplyMigrationsOnStartup", true))
        {
            var db = services.GetRequiredService<AppDbContext>();
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count > 0)
            {
                logger.LogInformation("Applying {Count} pending migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
            }

            await db.Database.MigrateAsync();
        }

        await services.GetRequiredService<IdentitySeeder>().SeedAsync();
    }
}

using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StudentAccessManagement.Web.Models;

namespace StudentAccessManagement.Web.Data;

/// <summary>
/// EF Core database context. IdentityDbContext&lt;ApplicationUser&gt; adds the
/// AspNetUsers, AspNetRoles, AspNetUserRoles, AspNetUserClaims,
/// AspNetRoleClaims, AspNetUserLogins and AspNetUserTokens tables.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Must be called first: it configures all Identity tables and keys.
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(user =>
        {
            user.Property(u => u.FirstName).HasMaxLength(ApplicationUser.NameMaxLength).IsRequired();
            user.Property(u => u.LastName).HasMaxLength(ApplicationUser.NameMaxLength).IsRequired();
            user.Property(u => u.NormalizedFullName).HasMaxLength(ApplicationUser.NameMaxLength * 2 + 1).IsRequired();
            user.HasIndex(u => u.CreatedAt);
            user.HasIndex(u => u.NormalizedFullName);
        });
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // SQLite has no native date type; values come back with DateTimeKind.Unspecified.
        // All application timestamps are written in UTC, so mark them as UTC when read.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateNormalizedNames();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        UpdateNormalizedNames();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void UpdateNormalizedNames()
    {
        foreach (var entry in ChangeTracker.Entries<ApplicationUser>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Entity.NormalizedFullName =
                    ApplicationUser.NormalizeFullName(entry.Entity.FirstName, entry.Entity.LastName);
            }
        }
    }

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value.Kind == DateTimeKind.Utc ? value : value.ToUniversalTime(),
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));
}

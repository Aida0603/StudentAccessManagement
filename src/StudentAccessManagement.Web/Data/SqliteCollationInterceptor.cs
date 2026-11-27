using System.Data.Common;
using System.Globalization;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace StudentAccessManagement.Web.Data;

/// <summary>
/// SQLite sorts text by code point, which puts Kazakh letters (Ә, Қ, Ө, Ұ, ...) after "Я".
/// This interceptor registers a culture-aware, case-insensitive collation on every
/// connection so that ORDER BY follows the Kazakh alphabet (А, Ә, Б, ... К, Қ, Л ...).
/// Russian and Latin names are ordered correctly by the same rules.
/// </summary>
public sealed class SqliteCollationInterceptor : DbConnectionInterceptor
{
    public const string CollationName = "UNICODE_NOCASE";

    private static readonly CompareInfo Comparer = CultureInfo.GetCultureInfo("kk-KZ").CompareInfo;

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) =>
        Register(connection);

    public override Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        Register(connection);
        return Task.CompletedTask;
    }

    private static void Register(DbConnection connection)
    {
        if (connection is SqliteConnection sqlite)
        {
            sqlite.CreateCollation(CollationName, (x, y) => Comparer.Compare(x, y, CompareOptions.IgnoreCase));
        }
    }
}

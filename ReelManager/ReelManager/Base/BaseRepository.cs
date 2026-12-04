using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Database;

namespace ReelManager.Base;

/// <summary>
/// Base repository providing SQL Server connection access and safe ORDER BY whitelist helper.
/// </summary>
public abstract class BaseRepository
{
    protected readonly IDbConnectionFactory ConnectionFactory;

    protected BaseRepository(IDbConnectionFactory connectionFactory)
    {
        ConnectionFactory = connectionFactory;
    }

    protected Task<SqlConnection> OpenConnectionAsync(CancellationToken ct = default) =>
        ConnectionFactory.OpenConnectionAsync(ct);

    /// <summary>
    /// Safe SQL ORDER BY builder using an explicit whitelist map. Never interpolates user input directly.
    /// </summary>
    protected static string BuildOrderBy(string? sortBy, bool ascending, IReadOnlyDictionary<string, string> allowedColumns, string defaultColumn)
    {
        var column = !string.IsNullOrWhiteSpace(sortBy) && allowedColumns.TryGetValue(sortBy.Trim(), out var mapped)
            ? mapped
            : defaultColumn;
        return $"ORDER BY {column} {(ascending ? "ASC" : "DESC")}";
    }
}

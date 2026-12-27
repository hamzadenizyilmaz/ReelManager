using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.Operations;

/// <summary>
/// Knows whether the database already has every script of this program version. After an update without a migration, queries would fail
/// one by one with unclear errors. Until the scripts are applied only sign-in, system and backup calls are served.
/// </summary>
public sealed class SchemaGate(IDatabaseSchemaManager schema, IAppSettingsService settings)
{
    private static readonly string[] Open = ["/api/auth", "/api/account", "/api/system", "/api/backup", "/api/installer", "/api/updates", "/api/docs", "/api/reelmanager.json", "/api/openapi.json"];
    private volatile bool _current;
    private long _nextCheck;

    internal static bool IsOpen(PathString path) =>
        !path.StartsWithSegments("/api", out var rest) || !rest.HasValue || rest == "/" || Open.Any(area => path.StartsWithSegments(area));

    /// <summary>False while scripts are missing. Checked again every five seconds, so a migration from the command line needs no restart.</summary>
    public async ValueTask<bool> IsCurrentAsync(CancellationToken ct)
    {
        if (_current || !settings.IsInstalled) return true;
        var now = Environment.TickCount64;
        if (now < Interlocked.Read(ref _nextCheck)) return false;
        try
        {
            var result = await schema.ValidateScriptsAsync(ct);
            // Without a readable history the database itself is the problem. The request then reports that.
            if (result.Scripts.Count == 0) return true;
            _current = result.Scripts.All(s => s.Error != DAL.Schema.DatabaseSchemaManager.NotApplied);
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException) { return true; }
        if (!_current) Interlocked.Exchange(ref _nextCheck, now + 5000);
        return _current;
    }

    public void Recheck() => Interlocked.Exchange(ref _nextCheck, 0);
}

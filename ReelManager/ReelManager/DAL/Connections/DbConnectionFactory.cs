using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;

namespace ReelManager.DAL.Connections;

/// <summary>
/// Microsoft SQL Server connection factory using Microsoft.Data.SqlClient and ADO.NET connection pooling.
/// </summary>
public sealed class DbConnectionFactory : IDbConnectionFactory
{
    private readonly object _sync = new();
    private readonly IAppSettingsService _settings;
    private readonly IOptionsMonitor<DatabaseOptions> _dbOptions;
    private string _connectionString;

    public DbConnectionFactory(IAppSettingsService settings, IOptionsMonitor<DatabaseOptions> dbOptions)
    {
        _settings = settings;
        _dbOptions = dbOptions;
        _connectionString = settings.ActiveConnectionString;
    }

    public string ConnectionString
    {
        get
        {
            lock (_sync)
            {
                return !string.IsNullOrWhiteSpace(_connectionString)
                    ? _connectionString
                    : _settings.ActiveConnectionString;
            }
        }
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ConnectionString);

    public void Reconfigure(string connectionString)
    {
        lock (_sync)
        {
            _connectionString = connectionString;
        }
    }

    public Task<SqlConnection> OpenConnectionAsync(CancellationToken ct = default)
    {
        if (!IsConfigured)
            throw new DomainException("DATABASE_NOT_CONFIGURED", "Microsoft SQL Server is not configured. Complete installation first.", 503);

        return OpenConnectionAsync(ConnectionString, ct);
    }

    private (string Source, int Timeout, int Pool, string Result)? _tuned;

    // Applies Database:CommandTimeout and MaxPoolSize. Recomputed only when a setting or the connection changes.
    private string Tune(string source)
    {
        var options = _dbOptions.CurrentValue;
        lock (_sync)
        {
            if (_tuned is { } t && t.Source == source && t.Timeout == options.CommandTimeout && t.Pool == options.MaxPoolSize) return t.Result;
            var result = new SqlConnectionStringBuilder(source)
            {
                CommandTimeout = Math.Clamp(options.CommandTimeout, 5, 600), MaxPoolSize = Math.Clamp(options.MaxPoolSize, 10, 1000),
                // The default pool remembers a failed login for up to a minute and would delay recovery after an outage.
                PoolBlockingPeriod = PoolBlockingPeriod.NeverBlock
            }.ConnectionString;
            _tuned = (source, options.CommandTimeout, options.MaxPoolSize, result);
            return result;
        }
    }

    public async Task<SqlConnection> OpenConnectionAsync(string connectionString, CancellationToken ct = default)
    {
        var tuned = Tune(connectionString);
        var opts = _dbOptions.CurrentValue;
        var maxRetries = opts.EnableRetry ? Math.Clamp(opts.MaxRetryCount, 1, 5) : 1;
        var baseDelayMs = Math.Clamp(opts.RetryDelayMilliseconds, 100, 5000);

        for (var attempt = 1; ; attempt++)
        {
            var conn = new SqlConnection(tuned);
            try
            {
                await conn.OpenAsync(ct);
                return conn;
            }
            catch (SqlException ex) when (attempt < maxRetries && IsTransientError(ex))
            {
                await conn.DisposeAsync();
                await Task.Delay(baseDelayMs * attempt, ct);
            }
            catch
            {
                await conn.DisposeAsync();
                throw;
            }
        }
    }

    private static bool IsTransientError(SqlException ex) => ex.Number is
        -2 or      // Timeout
        20 or      // Instance does not support encryption
        64 or      // Transport-level error
        233 or     // Connection initialization error
        1205 or    // Deadlock victim
        10053 or   // Transport-level error
        10054 or   // Connection forcibly closed
        10060 or   // Network/instance error
        40197 or   // Service error processing request
        40501 or   // Service is currently busy
        40613;     // Database currently unavailable
}

using ReelManager.Contracts.Configuration;

namespace ReelManager.Services.Configuration;

/// <summary>
/// Removes any obsolete legacy runtime-config.json file so appsettings.json remains the sole configuration source.
/// </summary>
public sealed class AppSettingsMigrationService
{
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<AppSettingsMigrationService> _logger;

    public AppSettingsMigrationService(IWebHostEnvironment env, ILogger<AppSettingsMigrationService> logger)
    {
        _env = env;
        _logger = logger;
    }

    public Task MigrateLegacyRuntimeConfigIfPresentAsync(CancellationToken ct = default)
    {
        var legacyCandidates = new[]
        {
            Path.Combine(_env.ContentRootPath, "App_Data", "runtime-config.json"),
            Path.Combine(_env.ContentRootPath, "data", "runtime-config.json")
        };

        foreach (var path in legacyCandidates)
        {
            if (!File.Exists(path)) continue;
            try
            {
                File.Delete(path);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not remove legacy runtime-config.json at {Path}", path);
            }
        }

        return Task.CompletedTask;
    }
}

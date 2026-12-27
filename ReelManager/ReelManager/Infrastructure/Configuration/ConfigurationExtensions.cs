using Microsoft.Extensions.Configuration.Json;

namespace ReelManager.Infrastructure.Configuration;

public static class ConfigurationExtensions
{
    /// <summary>
    /// Enforces Single-Source-of-Truth JSON configuration: removes all default JSON file sources
    /// (appsettings.{Environment}.json, secrets.json) and loads exclusively ReelManager's single appsettings.json,
    /// while preserving IIS/Kestrel hosting variables (ASPNETCORE_PORT, ASPNETCORE_TOKEN, ASPNETCORE_APPL_PATH, --urls).
    /// </summary>
    public static WebApplicationBuilder UseSingleAppSettings(this WebApplicationBuilder builder)
    {
        var basePath = File.Exists(Path.Combine(builder.Environment.ContentRootPath, "appsettings.json"))
            ? builder.Environment.ContentRootPath
            : AppContext.BaseDirectory;

        // Remove all default JSON configuration sources (appsettings.Development.json, secrets.json, etc.)
        for (var i = builder.Configuration.Sources.Count - 1; i >= 0; i--)
        {
            if (builder.Configuration.Sources[i] is JsonConfigurationSource)
            {
                builder.Configuration.Sources.RemoveAt(i);
            }
        }

        // Insert the single authoritative appsettings.json source
        builder.Configuration
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);

        return builder;
    }
}

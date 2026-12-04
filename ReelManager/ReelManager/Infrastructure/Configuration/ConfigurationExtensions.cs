namespace ReelManager.Infrastructure.Configuration;

public static class ConfigurationExtensions
{
    /// <summary>
    /// Enforces Single-Source-of-Truth configuration: clears ASP.NET Core's default
    /// environment-specific appsettings.{Environment}.json, User Secrets, and uncontrolled overrides,
    /// loading exclusively ReelManager's single appsettings.json with live reload.
    /// </summary>
    public static WebApplicationBuilder UseSingleAppSettings(this WebApplicationBuilder builder)
    {
        var basePath = File.Exists(Path.Combine(builder.Environment.ContentRootPath, "appsettings.json"))
            ? builder.Environment.ContentRootPath
            : AppContext.BaseDirectory;

        builder.Configuration.Sources.Clear();
        builder.Configuration
            .SetBasePath(basePath)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);

        return builder;
    }
}

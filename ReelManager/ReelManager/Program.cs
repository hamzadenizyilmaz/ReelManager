using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.Infrastructure.BackgroundServices;
using ReelManager.Infrastructure.CLI;
using ReelManager.Infrastructure.Configuration;
using ReelManager.Infrastructure.DependencyInjection;
using ReelManager.Services.Configuration;
using Serilog;

var isCli = CommandDispatcher.IsCliCommand(args);
var hostArgs = args.Length > 0 && string.Equals(args[0], "serve", StringComparison.OrdinalIgnoreCase)
    ? args.Skip(1).ToArray()
    : args;

var builder = WebApplication.CreateBuilder(hostArgs);
if (OperatingSystem.IsWindows() && !isCli)
{
    builder.Services.AddWindowsService();
}

// Single appsettings.json is the sole configuration authority
builder.UseSingleAppSettings();

builder.Host.UseSerilog((ctx, lc) =>
{
    lc.ReadFrom.Configuration(ctx.Configuration)
      .Enrich.FromLogContext();

    if (!isCli)
    {
        lc.WriteTo.Console()
          .WriteTo.File(Path.Combine(ctx.HostingEnvironment.ContentRootPath, "logs", "reelmanager-.log"),
              rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14, fileSizeLimitBytes: 50_000_000, rollOnFileSizeLimit: true);
    }
});

builder.WebHost.ConfigureKestrel(k =>
{
    k.AddServerHeader = false;
    var uploadOpts = builder.Configuration.GetSection(FileUploadOptions.Section).Get<FileUploadOptions>() ?? new FileUploadOptions();
    k.Limits.MaxRequestBodySize = uploadOpts.MaximumFileSizeBytes;
});

builder.Services.AddReelManagerCore(builder.Configuration, builder.Environment, isCli);

if (!isCli && int.TryParse(builder.Configuration["parent-pid"], out var parentId))
    builder.Services.AddHostedService(services => ActivatorUtilities.CreateInstance<ParentProcessWatcher>(services, parentId));

var app = builder.Build();

// One-time migration of any legacy runtime-config.json into appsettings.json
await app.Services.GetRequiredService<AppSettingsMigrationService>().MigrateLegacyRuntimeConfigIfPresentAsync();

if (isCli)
{
    using var cliScope = app.Services.CreateScope();
    Environment.ExitCode = await CommandDispatcher.ExecuteAsync(args, cliScope.ServiceProvider);
    return;
}

// The administrator reads the setup token from the file, and the desktop application shows it, before the setup page is opened.
var installation = app.Services.GetRequiredService<IAppSettingsService>();
if (!installation.IsInstalled) installation.GetOrCreateSetupToken();

// The desktop package updates its own database. Servers migrate explicitly, after a backup.
if (string.Equals(app.Configuration["auto-migrate"], "true", StringComparison.OrdinalIgnoreCase) &&
    installation.IsInstalled)
{
    var update = await app.Services.GetRequiredService<IDatabaseSchemaManager>()
        .ApplyUpdateScriptsAsync(app.Services.GetRequiredService<IDbConnectionFactory>().ConnectionString);
    if (!update.Success) app.Logger.LogError("MIGRATION_FAILED {Reason}", update.ErrorMessage);
}

app.UseReelManagerPipeline();
app.Run();

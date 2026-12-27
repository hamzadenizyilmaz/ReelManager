namespace ReelManager.Infrastructure.Configuration;

public static class OptionsRegistrationExtensions
{
    public static IServiceCollection AddReelManagerOptions(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<ApplicationOptions>(config.GetSection(ApplicationOptions.Section));
        services.Configure<InstallationOptions>(config.GetSection(InstallationOptions.Section));
        services.Configure<DatabaseOptions>(config.GetSection(DatabaseOptions.Section));
        services.Configure<ConnectionStringOptions>(config.GetSection(ConnectionStringOptions.Section));
        services.Configure<AuthenticationOptions>(config.GetSection(AuthenticationOptions.Section));
        services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
        services.Configure<SecurityOptions>(config.GetSection(SecurityOptions.Section));
        services.Configure<PasswordPolicyOptions>(config.GetSection(PasswordPolicyOptions.Section));
        services.Configure<CorsOptions>(config.GetSection(CorsOptions.Section));
        services.Configure<RateLimitOptions>(config.GetSection(RateLimitOptions.Section));
        services.Configure<ReverseProxyOptions>(config.GetSection(ReverseProxyOptions.Section));
        services.Configure<SwaggerOptions>(config.GetSection(SwaggerOptions.Section));
        services.Configure<FileUploadOptions>(config.GetSection(FileUploadOptions.Section));
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        services.Configure<InventoryOptions>(config.GetSection(InventoryOptions.Section));
        services.Configure<WebhookOptions>(config.GetSection(WebhookOptions.Section));
        services.Configure<ReportingOptions>(config.GetSection(ReportingOptions.Section));
        services.Configure<BackupOptions>(config.GetSection(BackupOptions.Section));
        services.Configure<UpdateOptions>(config.GetSection(UpdateOptions.Section));
        services.Configure<BackgroundServiceOptions>(config.GetSection(BackgroundServiceOptions.Section));
        services.Configure<CliOptions>(config.GetSection(CliOptions.Section));
        return services;
    }
}

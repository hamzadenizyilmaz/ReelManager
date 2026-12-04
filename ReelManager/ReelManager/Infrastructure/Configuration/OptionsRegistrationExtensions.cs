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
        services.Configure<StorageOptions>(config.GetSection(StorageOptions.Section));
        services.Configure<FileUploadOptions>(config.GetSection(FileUploadOptions.Section));
        services.Configure<SmtpOptions>(config.GetSection(SmtpOptions.Section));
        services.Configure<IntegrationOptions>(config.GetSection(IntegrationOptions.Section));
        services.Configure<InventoryOptions>(config.GetSection(InventoryOptions.Section));
        services.Configure<ComponentOptions>(config.GetSection(ComponentOptions.Section));
        services.Configure<ReelOptions>(config.GetSection(ReelOptions.Section));
        services.Configure<ProductionOptions>(config.GetSection(ProductionOptions.Section));
        services.Configure<ProcurementOptions>(config.GetSection(ProcurementOptions.Section));
        services.Configure<BarcodeOptions>(config.GetSection(BarcodeOptions.Section));
        services.Configure<LabelOptions>(config.GetSection(LabelOptions.Section));
        services.Configure<ReportingOptions>(config.GetSection(ReportingOptions.Section));
        services.Configure<ImportOptions>(config.GetSection(ImportOptions.Section));
        services.Configure<ExportOptions>(config.GetSection(ExportOptions.Section));
        services.Configure<NotificationOptions>(config.GetSection(NotificationOptions.Section));
        services.Configure<BackupOptions>(config.GetSection(BackupOptions.Section));
        services.Configure<UpdateOptions>(config.GetSection(UpdateOptions.Section));
        services.Configure<BackgroundServiceOptions>(config.GetSection(BackgroundServiceOptions.Section));
        services.Configure<LocalizationOptions>(config.GetSection(LocalizationOptions.Section));
        services.Configure<DesktopOptions>(config.GetSection(DesktopOptions.Section));
        services.Configure<CliOptions>(config.GetSection(CliOptions.Section));
        services.Configure<HealthCheckOptions>(config.GetSection(HealthCheckOptions.Section));
        return services;
    }
}

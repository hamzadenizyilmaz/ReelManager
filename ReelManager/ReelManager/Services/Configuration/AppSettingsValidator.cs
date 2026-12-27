using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Configuration;

namespace ReelManager.Services.Configuration;

public sealed class AppSettingsValidator : IAppSettingsValidator
{
    private static readonly (string Path, int Minimum, int Maximum)[] Ranges =
    [
        ("Security:MaximumLoginAttempts", 3, 20), ("Security:LockoutMinutes", 1, 1440), ("Security:PasswordPolicy:MinimumLength", 10, 128),
        ("Authentication:Cookie:ExpirationMinutes", 15, 43200), ("Inventory:ExpirationWarningDays", 1, 365), ("Reporting:MaximumExportRows", 100, 1000000),
        ("Backup:ScheduledHourUtc", 0, 23), ("Backup:RetentionDays", 1, 3650), ("BackgroundServices:AuditRetentionDays", 0, 3650)
    ];

    public ConfigurationValidationResult ValidateDocument(JsonObject root, bool requireInstalledSecrets)
    {
        var errors = new List<string>();

        var app = root["Application"] as JsonObject;
        if (app is null)
            errors.Add("Missing required 'Application' configuration section.");

        if (app?["DefaultLanguage"]?.GetValue<string>() is string lang && lang is not ("tr" or "en"))
            errors.Add("Unsupported language.");
        if (app?["DefaultCurrency"]?.GetValue<string>() is string currency &&
            (currency.Length != 3 || currency.Any(c => !char.IsAsciiLetterUpper(c))))
            errors.Add("Use a three-letter currency code.");
        if (root["Smtp"]?["Port"]?.GetValue<int>() is < 1 or > 65535)
            errors.Add("Invalid SMTP port.");
        if (app?["Name"]?.GetValue<string>() is string name && string.IsNullOrWhiteSpace(name))
            errors.Add("An application name is required.");

        foreach (var (path, minimum, maximum) in Ranges)
        {
            var parts = path.Split(':');
            JsonNode? node = root;
            foreach (var part in parts) node = node?[part];
            if (node is not null && (node is not JsonValue number || !number.TryGetValue<int>(out var value) || value < minimum || value > maximum))
                errors.Add($"{path} must be between {minimum} and {maximum}.");
        }
        if (root["Inventory"]?["DefaultAllocationStrategy"]?.GetValue<string>() is string strategy && strategy is not ("FEFO" or "FIFO"))
            errors.Add("Inventory:DefaultAllocationStrategy must be FEFO or FIFO.");

        var db = root["Database"] as JsonObject;
        var cmdTimeout = db?["CommandTimeout"]?.GetValue<int?>();
        if (cmdTimeout.HasValue && (cmdTimeout.Value < 5 || cmdTimeout.Value > 600))
            errors.Add("Database.CommandTimeout must be between 5 and 600 seconds.");

        var isInstalled = root["Installation"]?["IsInstalled"]?.GetValue<bool>() ?? false;
        if (requireInstalledSecrets || isInstalled)
        {
            var connStrings = root["ConnectionStrings"] as JsonObject;
            var activeConn = connStrings?["ReelManager"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(activeConn))
            {
                errors.Add("ConnectionStrings.ReelManager is required when Installation.IsInstalled is true.");
            }
            else
            {
                try
                {
                    var builder = new SqlConnectionStringBuilder(activeConn);
                    if (string.IsNullOrWhiteSpace(builder.DataSource))
                        errors.Add("ConnectionStrings.ReelManager must specify a SQL Server Data Source / Server.");
                }
                catch (ArgumentException)
                {
                    errors.Add("ConnectionStrings.ReelManager is not a valid SQL Server connection string.");
                }
            }

            var signingKey = root["Authentication"]?["Jwt"]?["SigningKey"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
                errors.Add("Authentication.Jwt.SigningKey must be at least 32 characters when installed.");
        }

        return new ConfigurationValidationResult(errors.Count == 0, errors);
    }
}

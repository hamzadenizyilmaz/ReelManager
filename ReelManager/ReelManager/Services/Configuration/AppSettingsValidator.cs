using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Configuration;

namespace ReelManager.Services.Configuration;

public sealed class AppSettingsValidator : IAppSettingsValidator
{
    public ConfigurationValidationResult ValidateDocument(JsonObject root, bool requireInstalledSecrets)
    {
        var errors = new List<string>();

        var app = root["Application"] as JsonObject;
        if (app is null)
            errors.Add("Missing required 'Application' configuration section.");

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
                catch (Exception ex)
                {
                    errors.Add($"ConnectionStrings.ReelManager is not a valid SQL Server connection string: {ex.Message}");
                }
            }

            var signingKey = root["Authentication"]?["Jwt"]?["SigningKey"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(signingKey) || signingKey.Length < 32)
                errors.Add("Authentication.Jwt.SigningKey must be at least 32 characters when installed.");
        }

        return new ConfigurationValidationResult(errors.Count == 0, errors);
    }
}

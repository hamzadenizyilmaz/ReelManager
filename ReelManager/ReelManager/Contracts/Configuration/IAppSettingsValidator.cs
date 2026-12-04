using System.Text.Json.Nodes;

namespace ReelManager.Contracts.Configuration;

public sealed record ConfigurationValidationResult(bool IsValid, IReadOnlyList<string> Errors);

public interface IAppSettingsValidator
{
    ConfigurationValidationResult ValidateDocument(JsonObject root, bool requireInstalledSecrets);
}

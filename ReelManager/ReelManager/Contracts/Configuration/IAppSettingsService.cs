using System.Text.Json.Nodes;

namespace ReelManager.Contracts.Configuration;

public sealed record SettingsPatchResult(
    bool Succeeded,
    bool RestartRequired,
    IReadOnlyList<string> UpdatedKeys,
    IReadOnlyList<string> Errors);

public sealed record MaskedSettingEntry(
    string Section,
    string Key,
    string Value,
    bool IsSecret,
    bool RequiresRestart,
    bool Editable = false);

public interface IAppSettingsService
{
    string AppSettingsFilePath { get; }
    bool IsInstalled { get; }
    string ActiveConnectionString { get; }
    string JwtSigningKey { get; }
    ApplicationOptions Application { get; }
    InstallationOptions Installation { get; }

    string GetOrCreateSetupToken();
    bool ValidateSetupToken(string? providedToken);
    void DeleteSetupToken();

    Task<IReadOnlyList<MaskedSettingEntry>> GetMaskedSettingsAsync(CancellationToken ct = default);
    Task<SettingsPatchResult> UpdateSettingsAsync(IReadOnlyDictionary<string, string?> updates, CancellationToken ct = default);
    Task SaveInstallationAsync(
        string connectionString,
        string appName,
        string baseUrl,
        string defaultLanguage,
        string timeZone,
        string defaultCurrency,
        CancellationToken ct = default);
    Task<JsonObject> ReadRawDocumentAsync(CancellationToken ct = default);
}

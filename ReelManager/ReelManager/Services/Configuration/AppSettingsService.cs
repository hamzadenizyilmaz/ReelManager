using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using ReelManager.Contracts.Configuration;
using ReelManager.Infrastructure.Configuration;

namespace ReelManager.Services.Configuration;

/// <summary>
/// Single-Source-of-Truth configuration service backed exclusively by appsettings.json.
/// Handles atomic updates, secret masking, setup token lifecycle, and live IConfiguration reload.
/// </summary>
public sealed class AppSettingsService : IAppSettingsService
{
    private const string MaskedValue = "********";

    private static readonly HashSet<string> SecretKeyFragments = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password", "SigningKey", "Secret", "ApiKey", "AccessKey", "SecretKey", "ConnectionStrings"
    };

    private static readonly HashSet<string> RestartRequiredPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Database:", "ConnectionStrings:", "Authentication:Jwt:SigningKey", "ReverseProxy:", "AllowedHosts"
    };

    private readonly IConfigurationRoot _configRoot;
    private readonly AtomicConfigurationWriter _writer;
    private readonly IAppSettingsValidator _validator;
    private readonly IOptionsMonitor<ApplicationOptions> _appOptions;
    private readonly IOptionsMonitor<InstallationOptions> _installOptions;
    private readonly IOptionsMonitor<ConnectionStringOptions> _connOptions;
    private readonly IOptionsMonitor<JwtOptions> _jwtOptions;
    private readonly string _setupTokenPath;
    private readonly object _tokenLock = new();
    private string _ephemeralSigningKey = string.Empty;

    public string AppSettingsFilePath { get; }

    public AppSettingsService(
        IConfiguration configuration,
        IWebHostEnvironment env,
        AtomicConfigurationWriter writer,
        IAppSettingsValidator validator,
        IOptionsMonitor<ApplicationOptions> appOptions,
        IOptionsMonitor<InstallationOptions> installOptions,
        IOptionsMonitor<ConnectionStringOptions> connOptions,
        IOptionsMonitor<JwtOptions> jwtOptions)
    {
        _configRoot = (IConfigurationRoot)configuration;
        _writer = writer;
        _validator = validator;
        _appOptions = appOptions;
        _installOptions = installOptions;
        _connOptions = connOptions;
        _jwtOptions = jwtOptions;

        var rootCandidate = Path.Combine(env.ContentRootPath, "appsettings.json");
        AppSettingsFilePath = File.Exists(rootCandidate)
            ? rootCandidate
            : Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var setupRel = appOptions.CurrentValue.SetupTokenFile;
        _setupTokenPath = Path.IsPathRooted(setupRel) ? setupRel : Path.Combine(env.ContentRootPath, setupRel);
        Directory.CreateDirectory(Path.GetDirectoryName(_setupTokenPath)!);
    }

    public bool IsInstalled =>
        _installOptions.CurrentValue.IsInstalled &&
        !string.IsNullOrWhiteSpace(ActiveConnectionString);

    public string ActiveConnectionString => _connOptions.CurrentValue.ReelManager;

    public string JwtSigningKey
    {
        get
        {
            var configured = _jwtOptions.CurrentValue.SigningKey;
            if (!string.IsNullOrWhiteSpace(configured))
                return configured;

            lock (_tokenLock)
            {
                if (string.IsNullOrWhiteSpace(_ephemeralSigningKey))
                    _ephemeralSigningKey = SecurityHelper.GenerateSecureToken(48);
                return _ephemeralSigningKey;
            }
        }
    }

    public ApplicationOptions Application => _appOptions.CurrentValue;
    public InstallationOptions Installation => _installOptions.CurrentValue;

    public string GetOrCreateSetupToken()
    {
        lock (_tokenLock)
        {
            if (File.Exists(_setupTokenPath))
            {
                var existing = File.ReadAllText(_setupTokenPath).Trim();
                if (!string.IsNullOrWhiteSpace(existing))
                    return existing;
            }
            var token = SecurityHelper.GenerateSecureToken(24);
            File.WriteAllText(_setupTokenPath, token);
            return token;
        }
    }

    public bool ValidateSetupToken(string? providedToken)
    {
        if (string.IsNullOrWhiteSpace(providedToken)) return false;
        var expected = GetOrCreateSetupToken();
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(providedToken.Trim()));
    }

    public void DeleteSetupToken()
    {
        lock (_tokenLock)
        {
            if (File.Exists(_setupTokenPath))
                File.Delete(_setupTokenPath);
        }
    }

    public Task<JsonObject> ReadRawDocumentAsync(CancellationToken ct = default) =>
        _writer.ReadAsync(AppSettingsFilePath, ct);

    public async Task<IReadOnlyList<MaskedSettingEntry>> GetMaskedSettingsAsync(CancellationToken ct = default)
    {
        var doc = await _writer.ReadAsync(AppSettingsFilePath, ct);
        var entries = new List<MaskedSettingEntry>();
        FlattenObject(doc, string.Empty, entries);
        return entries;
    }

    public async Task<SettingsPatchResult> UpdateSettingsAsync(IReadOnlyDictionary<string, string?> updates, CancellationToken ct = default)
    {
        if (updates.Count == 0)
            return new SettingsPatchResult(false, false, Array.Empty<string>(), new[] { "No settings provided." });

        var updatedKeys = new List<string>();
        var restartRequired = false;
        var validationErrors = new List<string>();

        await _writer.MutateAsync(AppSettingsFilePath, doc =>
        {
            foreach (var (keyPath, rawValue) in updates)
            {
                if (string.IsNullOrWhiteSpace(keyPath)) continue;
                if (rawValue == MaskedValue) continue;
                if (keyPath.StartsWith("Installation:", StringComparison.OrdinalIgnoreCase)) continue;

                SetNestedValue(doc, keyPath.Trim(), rawValue);
                updatedKeys.Add(keyPath.Trim());
                if (RestartRequiredPrefixes.Any(p => keyPath.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    restartRequired = true;
            }

            var validation = _validator.ValidateDocument(doc, requireInstalledSecrets: IsInstalled);
            if (!validation.IsValid)
            {
                validationErrors.AddRange(validation.Errors);
                throw new ValidationDomainException("Configuration validation failed.", validation.Errors);
            }

            return Task.CompletedTask;
        }, ct);

        _configRoot.Reload();
        return new SettingsPatchResult(true, restartRequired, updatedKeys, validationErrors);
    }

    public async Task SaveInstallationAsync(
        string connectionString,
        string appName,
        string baseUrl,
        string defaultLanguage,
        string timeZone,
        string defaultCurrency,
        CancellationToken ct = default)
    {
        await _writer.MutateAsync(AppSettingsFilePath, doc =>
        {
            var app = EnsureObject(doc, "Application");
            app["Name"] = appName.Trim();
            app["BaseUrl"] = baseUrl.Trim();
            app["DefaultLanguage"] = defaultLanguage.Trim();
            app["TimeZone"] = timeZone.Trim();
            app["DefaultCurrency"] = defaultCurrency.Trim().ToUpperInvariant();

            var inst = EnsureObject(doc, "Installation");
            inst["IsInstalled"] = true;
            inst["InstalledAt"] = DateTime.UtcNow.ToString("O");
            inst["InstalledVersion"] = Application.Version;

            var cs = EnsureObject(doc, "ConnectionStrings");
            cs["ReelManager"] = connectionString;

            var auth = EnsureObject(doc, "Authentication");
            var jwt = EnsureObject(auth, "Jwt");
            var currentKey = jwt["SigningKey"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(currentKey) || currentKey.Length < 32)
            {
                jwt["SigningKey"] = SecurityHelper.GenerateSecureToken(48);
            }

            var validation = _validator.ValidateDocument(doc, requireInstalledSecrets: true);
            if (!validation.IsValid)
                throw new ValidationDomainException("Installation configuration failed validation.", validation.Errors);

            return Task.CompletedTask;
        }, ct);

        _configRoot.Reload();
        DeleteSetupToken();
    }

    private static JsonObject EnsureObject(JsonObject parent, string key)
    {
        if (parent[key] is JsonObject existing) return existing;
        var created = new JsonObject();
        parent[key] = created;
        return created;
    }

    private static void SetNestedValue(JsonObject root, string colonPath, string? rawValue)
    {
        var parts = colonPath.Split(':', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return;

        var current = root;
        for (var i = 0; i < parts.Length - 1; i++)
        {
            current = EnsureObject(current, parts[i]);
        }

        var leafKey = parts[^1];
        if (rawValue is null)
        {
            current[leafKey] = null;
        }
        else if (bool.TryParse(rawValue, out var b))
        {
            current[leafKey] = b;
        }
        else if (int.TryParse(rawValue, out var n))
        {
            current[leafKey] = n;
        }
        else
        {
            current[leafKey] = rawValue;
        }
    }

    private static void FlattenObject(JsonObject obj, string prefix, List<MaskedSettingEntry> output)
    {
        foreach (var (key, node) in obj)
        {
            var path = string.IsNullOrEmpty(prefix) ? key : $"{prefix}:{key}";
            if (node is JsonObject childObj)
            {
                FlattenObject(childObj, path, output);
            }
            else if (node is JsonArray arr)
            {
                var section = path.Split(':')[0];
                var str = string.Join(", ", arr.Select(a => a?.ToString() ?? string.Empty));
                output.Add(new MaskedSettingEntry(section, path, str, IsSecretKey(path), IsRestartKey(path)));
            }
            else
            {
                var section = path.Split(':')[0];
                var isSecret = IsSecretKey(path);
                var raw = node?.ToString() ?? string.Empty;
                var display = isSecret && !string.IsNullOrWhiteSpace(raw) ? MaskedValue : raw;
                output.Add(new MaskedSettingEntry(section, path, display, isSecret, IsRestartKey(path)));
            }
        }
    }

    private static bool IsSecretKey(string path) =>
        SecretKeyFragments.Any(f => path.Contains(f, StringComparison.OrdinalIgnoreCase));

    private static bool IsRestartKey(string path) =>
        RestartRequiredPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}

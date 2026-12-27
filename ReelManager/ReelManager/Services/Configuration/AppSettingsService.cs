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
        ":Password", "SigningKey", "Secret", "ApiKey", "AccessKey", "SecretKey", "ConnectionStrings"
    };

    private static readonly HashSet<string> RestartRequiredPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "ConnectionStrings:", "Authentication:Jwt:SigningKey", "ReverseProxy:", "AllowedHosts"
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
            // An unattended setup page must not stay open forever with the same token.
            if (File.Exists(_setupTokenPath) && File.GetLastWriteTimeUtc(_setupTokenPath) > DateTime.UtcNow.AddHours(-24))
            {
                var existing = File.ReadAllText(_setupTokenPath).Trim();
                if (!string.IsNullOrWhiteSpace(existing))
                    return existing;
            }
            var token = SecurityHelper.GenerateSecureToken(24);
            File.WriteAllText(_setupTokenPath, token);
            if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(_setupTokenPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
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

        try
        {
        await _writer.MutateAsync(AppSettingsFilePath, doc =>
        {
            foreach (var (keyPath, rawValue) in updates)
            {
                if (rawValue == MaskedValue) continue;
                var parts = keyPath.Split(':');
                if (!CanEdit(keyPath) || parts.Any(string.IsNullOrWhiteSpace))
                    throw new ValidationDomainException("Invalid setting key.", code: "SETTING_INVALID");
                var current = doc;
                foreach (var part in parts[..^1])
                    current = current[part] as JsonObject ?? throw new ValidationDomainException("Unknown setting.", code: "SETTING_INVALID");
                var leaf = parts[^1];
                if (current[leaf] is not JsonValue value || rawValue is null)
                    throw new ValidationDomainException("Select an existing scalar setting.", code: "SETTING_INVALID");
                if (value.TryGetValue<string>(out _)) current[leaf] = rawValue.Trim();
                else if (value.TryGetValue<bool>(out _) && bool.TryParse(rawValue, out var flag)) current[leaf] = flag;
                else if (value.TryGetValue<int>(out _) && int.TryParse(rawValue, out var number)) current[leaf] = number;
                else throw new ValidationDomainException("Invalid setting type.", code: "SETTING_INVALID");
                updatedKeys.Add(keyPath.Trim());
                if (RestartRequiredPrefixes.Any(p => keyPath.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
                    restartRequired = true;
            }

            if (updatedKeys.Count == 0) throw new ValidationDomainException("No changes supplied.", code: "SETTING_INVALID");
            var validation = _validator.ValidateDocument(doc, requireInstalledSecrets: IsInstalled);
            if (!validation.IsValid)
            {
                validationErrors.AddRange(validation.Errors);
                throw new ValidationDomainException("Configuration validation failed.", validation.Errors, "SETTING_INVALID");
            }

            return Task.CompletedTask;
        }, ct);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            throw new DomainException("CONFIG_WRITE_FAILED", ex.Message, 500);
        }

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
            // Requests for other host names are refused, so the public address given in the setup has to be on the list.
            var hosts = (doc["AllowedHosts"]?.GetValue<string>() ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            if (Uri.TryCreate(baseUrl.Trim(), UriKind.Absolute, out var address) && !hosts.Contains("*") && !hosts.Contains(address.Host, StringComparer.OrdinalIgnoreCase))
                doc["AllowedHosts"] = string.Join(';', hosts.Append(address.Host));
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
                output.Add(new MaskedSettingEntry(section, path, IsSecretKey(path) ? MaskedValue : str, IsSecretKey(path), IsRestartKey(path)));
            }
            else
            {
                var section = path.Split(':')[0];
                var isSecret = IsSecretKey(path);
                var raw = node?.ToString() ?? string.Empty;
                var display = isSecret && !string.IsNullOrWhiteSpace(raw) ? MaskedValue : raw;
                output.Add(new MaskedSettingEntry(section, path, display, isSecret, IsRestartKey(path), node is JsonValue && CanEdit(path)));
            }
        }
    }

    // Keep bootstrap, host, connection and filesystem trust settings out of runtime edits.
    private static bool CanEdit(string path) => path is
        "Application:Name" or "Application:DefaultLanguage" or "Application:DefaultCurrency" or
        "Database:CommandTimeout" or "Smtp:Enabled" or "Smtp:Host" or "Smtp:Port" or
        "Smtp:Username" or "Smtp:Password" or "Smtp:SenderAddress" or "Smtp:SenderName" or
        "Security:MaximumLoginAttempts" or "Security:LockoutMinutes" or "Security:PasswordPolicy:MinimumLength" or
        "Security:PasswordPolicy:RequireSpecialCharacter" or "Authentication:Cookie:ExpirationMinutes" or
        "Inventory:DefaultAllocationStrategy" or "Inventory:EnableLowStockNotifications" or "Inventory:EnableExpirationNotifications" or "Inventory:ExpirationWarningDays" or
        "Reporting:MaximumExportRows" or "Backup:ScheduledBackup" or "Backup:ScheduledHourUtc" or "Backup:RetentionDays" or
        "BackgroundServices:AuditRetentionDays" or "Updates:Enabled";

    private static bool IsSecretKey(string path) =>
        SecretKeyFragments.Any(f => path.Contains(f, StringComparison.OrdinalIgnoreCase));

    private static bool IsRestartKey(string path) =>
        RestartRequiredPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}

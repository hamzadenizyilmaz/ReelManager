using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.DTOs;

namespace ReelManager.Services.Installer;

/// <summary>
/// Microsoft SQL Server exclusive Web &amp; CLI Installer service.
/// </summary>
public sealed partial class InstallerService : BaseService
{
    [GeneratedRegex(@"^[A-Za-z0-9_\-]{1,128}$", RegexOptions.Compiled)]
    private static partial Regex SafeDatabaseNameRegex();

    private static readonly SemaphoreSlim InstallLock = new(1, 1);

    private readonly IAppSettingsService _settings;
    private readonly IDbConnectionFactory _connectionFactory;
    private readonly IDatabaseSchemaManager _schemaManager;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<InstallerService> _logger;

    public InstallerService(
        IAppSettingsService settings,
        IDbConnectionFactory connectionFactory,
        IDatabaseSchemaManager schemaManager,
        IWebHostEnvironment env,
        ILogger<InstallerService> logger)
    {
        _settings = settings;
        _connectionFactory = connectionFactory;
        _schemaManager = schemaManager;
        _env = env;
        _logger = logger;
    }

    public InstallerStatusDto GetStatus()
    {
        var isInstalled = _settings.IsInstalled;
        if (!isInstalled)
        {
            _settings.GetOrCreateSetupToken();
        }
        return new InstallerStatusDto(
            IsInstalled: isInstalled,
            IsLocked: isInstalled,
            Version: _settings.Application.Version,
            DatabaseEngine: "Microsoft SQL Server",
            SetupTokenRequired: !isInstalled,
            SetupTokenHintPath: isInstalled ? null : _settings.Application.SetupTokenFile);
    }

    public SystemRequirementsDto CheckRequirements()
    {
        var checks = new List<SystemRequirementItemDto>();

        var runtimeOk = Environment.Version.Major >= 10;
        checks.Add(new("Runtime (.NET 10+)", runtimeOk ? "Pass" : "Fail", Environment.Version.ToString(), "10.0+", runtimeOk));

        var dataDir = ResolveContentPath(_settings.Application.DataDirectory);
        var dataWritable = CheckDirectoryWritable(dataDir);
        checks.Add(new("Data Directory Writable", dataWritable ? "Pass" : "Fail", dataDir, "Read/Write", dataWritable));

        var appSettingsWritable = File.Exists(_settings.AppSettingsFilePath) && !new FileInfo(_settings.AppSettingsFilePath).IsReadOnly;
        checks.Add(new("appsettings.json Writable", appSettingsWritable ? "Pass" : "Fail", "appsettings.json", "Read/Write", appSettingsWritable));

        var keysDir = ResolveContentPath("keys");
        var keysWritable = CheckDirectoryWritable(keysDir);
        checks.Add(new("Keys Directory Writable", keysWritable ? "Pass" : "Fail", keysDir, "Read/Write", keysWritable));

        long freeMb = 0;
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(dataDir)) ?? dataDir;
            var drive = new DriveInfo(root);
            freeMb = drive.AvailableFreeSpace / (1024 * 1024);
        }
        catch { freeMb = 1024; }

        var diskOk = freeMb >= 100;
        checks.Add(new("Available Disk Space", diskOk ? "Pass" : "Fail", $"{freeMb} MB", ">= 100 MB", diskOk));
        checks.Add(new("Database Engine", "Pass", "Microsoft SQL Server (Microsoft.Data.SqlClient + Dapper)", "SQL Server 2022+", true));

        return new SystemRequirementsDto(
            AllPassed: checks.All(c => c.Passed),
            RuntimeVersion: RuntimeInformation.FrameworkDescription,
            OperatingSystem: RuntimeInformation.OSDescription,
            Architecture: RuntimeInformation.OSArchitecture.ToString(),
            FreeDiskSpaceMb: freeMb,
            Checks: checks);
    }

    public async Task<ServiceResult<DatabaseTestResult>> TestDatabaseAsync(DatabaseConfigRequest req, bool bypassTokenCheck, CancellationToken ct)
    {
        if (_settings.IsInstalled)
            return Failure<DatabaseTestResult>("INSTALLER_LOCKED", "ReelManager is already installed.", 403);

        if (!bypassTokenCheck && !_settings.ValidateSetupToken(req.SetupToken))
            return Failure<DatabaseTestResult>("INVALID_SETUP_TOKEN", "Invalid or missing setup token.", 403);

        string connStr;
        try
        {
            connStr = BuildConnectionString(req);
        }
        catch (Exception ex)
        {
            return Success(new DatabaseTestResult(false, null, null, null, null, false, false, false, ex.Message));
        }

        var result = await _schemaManager.TestConnectionAsync(connStr, ct);
        return Success(result);
    }

    public async Task<ServiceResult<InstallResultDto>> ExecuteInstallAsync(InstallExecuteRequest req, bool bypassTokenCheck, CancellationToken ct)
    {
        if (_settings.IsInstalled)
            return Failure<InstallResultDto>("INSTALLER_LOCKED", "ReelManager is already installed and installer is locked.", 403);

        if (!bypassTokenCheck && !_settings.ValidateSetupToken(req.SetupToken))
            return Failure<InstallResultDto>("INVALID_SETUP_TOKEN", "Invalid or missing setup token.", 403);

        if (!req.AcceptedLicense)
            return Failure<InstallResultDto>("LICENSE_REQUIRED", "You must accept the AGPL-3.0 license to continue.", 422);

        if (req.AdminPassword.Length < 10)
            return Failure<InstallResultDto>("WEAK_PASSWORD", "Administrator password must be at least 10 characters.", 422);

        if (!await InstallLock.WaitAsync(TimeSpan.FromSeconds(2), ct))
            return Failure<InstallResultDto>("INSTALL_IN_PROGRESS", "Another installation is currently running.", 409);

        try
        {
            if (_settings.IsInstalled)
                return Failure<InstallResultDto>("INSTALLER_LOCKED", "ReelManager is already installed.", 403);

            var dbName = string.IsNullOrWhiteSpace(req.Database.Database) ? "ReelManager" : req.Database.Database.Trim();
            if (!SafeDatabaseNameRegex().IsMatch(dbName))
                return Failure<InstallResultDto>("INVALID_DATABASE_NAME", "Database name may only contain letters, digits, underscores, and hyphens (1–128 chars).", 422);

            if (req.Database.CreateDatabaseIfNotExists)
            {
                await EnsureDatabaseExistsAsync(req.Database, dbName, ct);
            }

            var connStr = BuildConnectionString(req.Database);

            var testResult = await _schemaManager.TestConnectionAsync(connStr, ct);
            if (!testResult.Success)
                return Failure<InstallResultDto>("DATABASE_CONNECTION_FAILED", testResult.ErrorMessage ?? "Cannot connect to Microsoft SQL Server.", 400);

            if (testResult.HasExistingTables && !testResult.IsReelManagerInstalled)
            {
                return Failure<InstallResultDto>("NON_EMPTY_DATABASE",
                    $"Database '{dbName}' already contains non-ReelManager tables. Choose an empty database or an existing ReelManager database.", 409);
            }

            var applyResult = await _schemaManager.ApplyInstallScriptsAsync(connStr, ct);
            if (!applyResult.Success)
                return Failure<InstallResultDto>("SCHEMA_INSTALL_FAILED", applyResult.ErrorMessage ?? "T-SQL schema installation failed.", 500);

            await using var conn = await _connectionFactory.OpenConnectionAsync(connStr, ct);
            await using var tx = (SqlTransaction)await conn.BeginTransactionAsync(ct);

            var now = DateTime.UtcNow;
            var passwordHash = SecurityHelper.HashPassword(req.AdminPassword);
            var securityStamp = SecurityHelper.GenerateSecureToken(16);

            var existingAdmin = await conn.ExecuteScalarAsync<long?>(
                new CommandDefinition(
                    "SELECT Id FROM dbo.Users WHERE LOWER(Email) = LOWER(@Email) OR LOWER(Username) = LOWER(@Username)",
                    new { Email = req.AdminEmail.Trim(), Username = req.AdminUsername.Trim() },
                    tx,
                    cancellationToken: ct));

            long adminUserId;
            if (existingAdmin.HasValue)
            {
                adminUserId = existingAdmin.Value;
            }
            else
            {
                adminUserId = await conn.ExecuteScalarAsync<long>(
                    new CommandDefinition(
                        @"INSERT INTO dbo.Users (Username, Email, FirstName, LastName, PasswordHash, SecurityStamp, IsActive, IsLockedOut, FailedLoginCount, MustChangePassword, MfaEnabled, Language, Theme, CreatedAt, UpdatedAt)
                          VALUES (@Username, @Email, @FirstName, @LastName, @PasswordHash, @SecurityStamp, 1, 0, 0, 0, 0, @Language, N'system', @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                        new
                        {
                            Username = req.AdminUsername.Trim(),
                            Email = req.AdminEmail.Trim().ToLowerInvariant(),
                            FirstName = req.AdminFirstName.Trim(),
                            LastName = req.AdminLastName.Trim(),
                            PasswordHash = passwordHash,
                            SecurityStamp = securityStamp,
                            Language = req.DefaultLanguage,
                            Now = now
                        },
                        tx,
                        cancellationToken: ct));
            }

            var superAdminRoleId = await conn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT Id FROM dbo.Roles WHERE Name = N'SuperAdmin'", transaction: tx, cancellationToken: ct));

            var hasRole = await conn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.UserRoles WHERE UserId = @UserId AND RoleId = @RoleId",
                    new { UserId = adminUserId, RoleId = superAdminRoleId }, tx, cancellationToken: ct));

            if (hasRole == 0)
            {
                await conn.ExecuteAsync(
                    new CommandDefinition("INSERT INTO dbo.UserRoles (UserId, RoleId, AssignedAt) VALUES (@UserId, @RoleId, @Now)",
                        new { UserId = adminUserId, RoleId = superAdminRoleId, Now = now }, tx, cancellationToken: ct));
            }

            var whExists = await conn.ExecuteScalarAsync<long>(
                new CommandDefinition("SELECT COUNT(1) FROM dbo.Warehouses", transaction: tx, cancellationToken: ct));
            if (whExists == 0)
            {
                await conn.ExecuteAsync(
                    new CommandDefinition(
                        @"INSERT INTO dbo.Warehouses (Code, Name, Description, IsDefault, IsActive, CreatedAt, UpdatedAt)
                          VALUES (N'WH-MAIN', N'Main Warehouse', N'Default electronics storage warehouse', 1, 1, @Now, @Now)",
                        new { Now = now },
                        tx,
                        cancellationToken: ct));
            }

            await tx.CommitAsync(ct);

            await _settings.SaveInstallationAsync(
                connStr, req.ApplicationName, req.PublicUrl,
                req.DefaultLanguage, req.DefaultTimeZone, req.DefaultCurrency, ct);

            _connectionFactory.Reconfigure(connStr);

            _logger.LogInformation("ReelManager {Version} installation completed on Microsoft SQL Server ({Database})", _settings.Application.Version, dbName);

            return Created(new InstallResultDto(
                Installed: true,
                Version: _settings.Application.Version,
                DatabaseName: dbName,
                ServerVersion: testResult.ServerVersion,
                ServerEdition: testResult.ServerEdition,
                ScriptsApplied: applyResult.Scripts.Count(s => s.Applied),
                AdminUserId: adminUserId,
                AdminEmail: req.AdminEmail.Trim().ToLowerInvariant(),
                CompletedAtUtc: now));
        }
        finally
        {
            InstallLock.Release();
        }
    }

    public static string BuildConnectionString(DatabaseConfigRequest req, string? overrideDatabase = null)
    {
        var host = string.IsNullOrWhiteSpace(req.Host) ? "localhost" : req.Host.Trim();
        string dataSource;

        if (!string.IsNullOrWhiteSpace(req.InstanceName))
        {
            dataSource = host.Contains('\\') ? host : $"{host}\\{req.InstanceName.Trim()}";
        }
        else if (req.Port is > 0 && req.Port != 1433 && !host.Contains(',') && !host.Contains('\\'))
        {
            dataSource = $"{host},{req.Port.Value}";
        }
        else
        {
            dataSource = host;
        }

        var isLocalDb = dataSource.StartsWith("(localdb)\\", StringComparison.OrdinalIgnoreCase);

        var builder = new SqlConnectionStringBuilder
        {
            DataSource = dataSource,
            InitialCatalog = overrideDatabase ?? (string.IsNullOrWhiteSpace(req.Database) ? "ReelManager" : req.Database.Trim()),
            IntegratedSecurity = req.IntegratedSecurity || isLocalDb,
            Encrypt = isLocalDb ? false : req.Encrypt,
            TrustServerCertificate = req.TrustServerCertificate,
            ConnectTimeout = Math.Clamp(req.ConnectionTimeoutSeconds, 5, 120),
            Pooling = true,
            ApplicationName = "ReelManager"
        };

        if (!builder.IntegratedSecurity)
        {
            if (string.IsNullOrWhiteSpace(req.Username))
                throw new ArgumentException("SQL Server username is required when Windows Integrated Authentication is disabled.");
            builder.UserID = req.Username.Trim();
            builder.Password = req.Password ?? string.Empty;
        }

        return builder.ConnectionString;
    }

    private async Task EnsureDatabaseExistsAsync(DatabaseConfigRequest req, string dbName, CancellationToken ct)
    {
        var masterConnStr = BuildConnectionString(req, overrideDatabase: "master");
        await using var conn = await _connectionFactory.OpenConnectionAsync(masterConnStr, ct);
        var exists = await conn.ExecuteScalarAsync<int>(
            new CommandDefinition("SELECT COUNT(1) FROM sys.databases WHERE name = @DbName", new { DbName = dbName }, cancellationToken: ct));

        if (exists == 0)
        {
            // dbName already strictly validated by SafeDatabaseNameRegex
            await conn.ExecuteAsync(new CommandDefinition($"CREATE DATABASE [{dbName}];", commandTimeout: 60, cancellationToken: ct));
        }
    }

    private string ResolveContentPath(string relativeOrAbsolute) =>
        Path.IsPathRooted(relativeOrAbsolute) ? relativeOrAbsolute : Path.Combine(_env.ContentRootPath, relativeOrAbsolute);

    private static bool CheckDirectoryWritable(string dir)
    {
        try
        {
            Directory.CreateDirectory(dir);
            var probe = Path.Combine(dir, $".write-probe-{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}

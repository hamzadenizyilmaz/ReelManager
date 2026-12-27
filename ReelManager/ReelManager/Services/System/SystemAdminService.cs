using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.System;

public sealed class CreateUserRequest
{
    [Required] public string Username { get; set; } = string.Empty;
    [Required, EmailAddress] public string Email { get; set; } = string.Empty;
    [Required] public string FirstName { get; set; } = string.Empty;
    [Required] public string LastName { get; set; } = string.Empty;
    [Required, MinLength(10)] public string Password { get; set; } = string.Empty;
    public string RoleName { get; set; } = "Engineer";
    public bool MustChangePassword { get; set; }
}

public sealed class CreateApiKeyRequest
{
    [Required] public string Name { get; set; } = string.Empty;
    public string[] Scopes { get; set; } = new[] { Permissions.ComponentsView, Permissions.InventoryView };
    public DateTime? ExpiresAt { get; set; }
}

public sealed class AuditFilter
{
    public int Limit { get; set; } = 100;
    public long? BeforeId { get; set; }
    public string? User { get; set; }
    public string? Module { get; set; }
    public string? ErrorCode { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool FailedOnly { get; set; }
}

public sealed class UpdateSettingRequest
{
    [Required] public string SettingKey { get; set; } = string.Empty;
    public string? SettingValue { get; set; }
}

public sealed partial class SystemAdminService : BaseService
{
    private readonly IDbConnectionFactory _dbFactory;
    private readonly ITransactionManager _txManager;

    private readonly IOptionsMonitor<SecurityOptions> _security;

    public SystemAdminService(IDbConnectionFactory dbFactory, ITransactionManager txManager, IOptionsMonitor<SecurityOptions> security)
    {
        _dbFactory = dbFactory;
        _txManager = txManager;
        _security = security;
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListUsersAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT u.Id, u.Username, u.Email, u.FirstName, u.LastName, u.IsActive, CAST(CASE WHEN u.IsLockedOut = 1 AND u.LockedOutUntil > SYSUTCDATETIME() THEN 1 ELSE 0 END AS BIT) AS IsLockedOut,
                     u.MfaEnabled, u.MustChangePassword, u.LastLoginAt, u.CreatedAt,
                     (SELECT STRING_AGG(r.Name, ',') FROM Roles r INNER JOIN UserRoles ur ON ur.RoleId = r.Id WHERE ur.UserId = u.Id) AS Roles,
                     (SELECT MIN(RoleId) FROM UserRoles WHERE UserId=u.Id HAVING COUNT(*)=1) AS RoleId
              FROM Users u ORDER BY u.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<long>> CreateUserAsync(CreateUserRequest req, long actor, CancellationToken ct)
    {
        if (!_security.CurrentValue.PasswordPolicy.Accepts(req.Password))
            return Failure<long>("WEAK_PASSWORD", "Password does not meet policy.", 422);
        if (new[] { req.Username, req.Email, req.FirstName, req.LastName, req.RoleName }.Any(s => string.IsNullOrWhiteSpace(s) || s.Length > 191))
            return Failure<long>("VALIDATION_ERROR", "Check name and role.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var now = DateTime.UtcNow;
        var role = await scope.Connection.QuerySingleOrDefaultAsync<(long Id, string Name)>(
            "SELECT Id, Name FROM Roles WITH (HOLDLOCK) WHERE Name = @RoleName", new { req.RoleName }, scope.Transaction);
        if (role.Id == 0) return Failure<long>("VALIDATION_ERROR", "Unknown role.", 422);
        var canGrant = await scope.Connection.ExecuteScalarAsync<int>(
            @"SELECT CASE WHEN EXISTS (
                  SELECT 1 FROM UserRoles ur JOIN Roles r ON r.Id = ur.RoleId WHERE ur.UserId = @actor AND r.Name = 'SuperAdmin'
              ) OR (@name <> 'SuperAdmin' AND NOT EXISTS (
                  SELECT PermissionId FROM RolePermissions WHERE RoleId = @id
                  EXCEPT SELECT rp.PermissionId FROM RolePermissions rp JOIN UserRoles ur ON ur.RoleId = rp.RoleId WHERE ur.UserId = @actor
              )) THEN 1 ELSE 0 END", new { actor, role.Id, role.Name }, scope.Transaction);
        if (canGrant != 1) return Failure<long>("FORBIDDEN", "Cannot grant this role.", 403);

        // Usernames and addresses share one sign-in field, so neither may equal another account's name or address.
        if (await scope.Connection.ExecuteScalarAsync<int>(
            $@"SELECT COUNT(*) FROM Users WITH (UPDLOCK, HOLDLOCK) WHERE Email IN (@email {Authentication.AuthService.IdentityCollation}, @name {Authentication.AuthService.IdentityCollation})
               OR Username IN (@email {Authentication.AuthService.IdentityCollation}, @name {Authentication.AuthService.IdentityCollation})",
            new { email = req.Email.Trim(), name = req.Username.Trim() }, scope.Transaction) > 0)
            return Failure<long>("CONFLICT", "Username or email already in use.", 409);

        var hash = SecurityHelper.HashPassword(req.Password);
        var stamp = SecurityHelper.GenerateSecureToken(16);

        var userId = await scope.Connection.ExecuteScalarAsync<long>(
            @"INSERT INTO Users (Username, Email, FirstName, LastName, PasswordHash, SecurityStamp, IsActive, IsLockedOut, FailedLoginCount, MustChangePassword, MfaEnabled, Language, Theme, CreatedAt, UpdatedAt)
              VALUES (@Username, @Email, @FirstName, @LastName, @Hash, @Stamp, 1, 0, 0, @MustChange, 0, 'en', 'system', @Now, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { Username = req.Username.Trim(), Email = req.Email.Trim().ToLowerInvariant(), FirstName = req.FirstName.Trim(), LastName = req.LastName.Trim(), Hash = hash, Stamp = stamp, MustChange = req.MustChangePassword ? 1 : 0, Now = now },
            scope.Transaction);

        await scope.Connection.ExecuteAsync(
            "INSERT INTO UserRoles (UserId, RoleId, AssignedAt) VALUES (@UserId, @RoleId, @Now)",
            new { UserId = userId, RoleId = role.Id, Now = now }, scope.Transaction);

        await scope.CommitAsync(ct);
        return Created(userId, "User created.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListRolesAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT r.*, (SELECT COUNT(1) FROM RolePermissions rp WHERE rp.RoleId = r.Id) AS PermissionCount,
                     (SELECT STRING_AGG(p.Code, ',') WITHIN GROUP(ORDER BY p.Code)
                      FROM RolePermissions rp JOIN Permissions p ON p.Id=rp.PermissionId WHERE rp.RoleId=r.Id) AS Codes,
                     (SELECT COUNT(1) FROM UserRoles ur WHERE ur.RoleId = r.Id) AS UserCount
              FROM Roles r ORDER BY r.Id")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListPermissionsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT * FROM Permissions ORDER BY Module, Code")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<object>> CreateApiKeyAsync(long userId, CreateApiKeyRequest req, CancellationToken ct)
    {
        if (req.ExpiresAt.HasValue && req.ExpiresAt.Value.ToUniversalTime() <= DateTime.UtcNow)
            return Failure<object>("API_KEY_EXPIRY", "Expiry must be in the future.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var (roles, permissions) = await Authentication.AuthService.GetUserRolesAndPermissionsAsync(conn, userId);
        if (req.Scopes is not { Length: > 0 } || req.Scopes.Any(scope =>
            !Permissions.All.Any(p => p.Code == scope) ||
            (!roles.Contains("SuperAdmin") && !permissions.Contains(scope))))
            return Failure<object>("INVALID_SCOPE", "Choose only permissions you hold.", 403);
        var plainKey = $"rmk_{SecurityHelper.GenerateSecureToken(32)}";
        var prefix = plainKey[..12];
        var hash = SecurityHelper.Sha256Hex(plainKey);
        var now = DateTime.UtcNow;

        var id = await conn.ExecuteScalarAsync<long>(
            @"INSERT INTO ApiKeys (UserId, Name, KeyPrefix, KeyHash, ScopesJson, IsActive, ExpiresAt, CreatedAt)
              VALUES (@UserId, @Name, @Prefix, @Hash, @Scopes, 1, @Exp, @Now); SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
            new { UserId = userId, Name = req.Name.Trim(), Prefix = prefix, Hash = hash, Scopes = JsonSerializer.Serialize(req.Scopes), Exp = req.ExpiresAt?.ToUniversalTime(), Now = now });
        return Created<object>(new { Id = id, req.Name, KeyPrefix = prefix, ApiKey = plainKey, Note = "Store this API key securely; it will not be shown again." }, "API key created.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListApiKeysAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT k.Id, k.Name, k.KeyPrefix, k.ScopesJson, k.IsActive, k.ExpiresAt, k.LastUsedAt, k.CreatedAt, u.Username
              FROM ApiKeys k INNER JOIN Users u ON u.Id = k.UserId ORDER BY k.CreatedAt DESC")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult> RevokeApiKeyAsync(long id, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var changed = await conn.ExecuteAsync("UPDATE ApiKeys SET IsActive = 0 WHERE Id = @Id", new { Id = id });
        if (changed == 0) return Failure("NOT_FOUND", "API key not found.", 404);
        return Success("API key revoked.");
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListAuditLogsAsync(AuditFilter filter, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(new CommandDefinition(
            $@"SELECT TOP (@Limit) a.Id, a.CreatedAt, u.Username, a.Action, a.EntityType, a.EntityId, a.Method, a.Path, a.StatusCode, a.ErrorCode, a.IpAddress, a.CorrelationId, CAST(NULL AS NVARCHAR(20)) AS ErrorId
              FROM AuditLogs a LEFT JOIN Users u ON u.Id = a.UserId
              WHERE (@BeforeId IS NULL OR a.Id < @BeforeId) AND (@Module IS NULL OR a.EntityType = @Module) AND (@ErrorCode IS NULL OR a.ErrorCode = @ErrorCode)
                AND (@User IS NULL OR u.Username = @User {Authentication.AuthService.IdentityCollation}) AND (@From IS NULL OR a.CreatedAt >= @From) AND (@To IS NULL OR a.CreatedAt < @To)
                AND (@FailedOnly = 0 OR a.StatusCode >= 400)
              ORDER BY a.Id DESC OPTION (RECOMPILE)",
            new { Limit = Math.Clamp(filter.Limit, 1, 500), filter.BeforeId, Module = Blank(filter.Module), ErrorCode = Blank(filter.ErrorCode), User = Blank(filter.User),
                From = filter.From?.ToUniversalTime(), To = filter.To?.ToUniversalTime(), filter.FailedOnly }, cancellationToken: ct))).ToList();
        // Dapper shares the column list between parallel queries. The column exists already, so only this row's value is set.
        foreach (IDictionary<string, object?> row in rows.Cast<IDictionary<string, object?>>())
            row["ErrorId"] = ErrorCatalog.Find(row["ErrorCode"] as string)?.Id;
        return Success<IReadOnlyList<object>>(rows);
    }

    private static string? Blank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public async Task<ServiceResult<IReadOnlyList<object>>> ListSecurityEventsAsync(int limit, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync(
            @"SELECT TOP (@Limit) s.*, u.Username FROM SecurityEvents s LEFT JOIN Users u ON u.Id = s.UserId ORDER BY s.Id DESC",
            new { Limit = Math.Clamp(limit, 1, 500) })).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListNotificationsAsync(long userId, bool seesInventory, CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(
            @"SELECT TOP 100 n.Id, n.Title, n.Message, n.Severity, n.NotificationType, n.CreatedAt, n.Quantity,
                     n.UserId, n.LinkUrl, COALESCE(r.ReadAt, CASE WHEN n.UserId IS NOT NULL THEN n.ReadAt END) AS ReadAt,
                     CAST(CASE WHEN r.ReadAt IS NOT NULL OR (n.UserId IS NOT NULL AND n.IsRead=1) THEN 1 ELSE 0 END AS bit) AS IsRead
              FROM Notifications n LEFT JOIN NotificationReads r ON r.NotificationId=n.Id AND r.UserId=@userId
              WHERE n.UserId=@userId OR (n.UserId IS NULL AND (@seesInventory = 1 OR n.NotificationType NOT IN (N'LowStock', N'Expiring')))
              ORDER BY n.CreatedAt DESC, n.Id DESC", new { userId, seesInventory });
        return Success<IReadOnlyList<object>>(rows.ToList());
    }

    public async Task<ServiceResult> MarkNotificationReadAsync(long userId, long notificationId, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var args = new { userId, notificationId };
        var personal = await scope.Connection.ExecuteScalarAsync<int?>(
            @"SELECT CASE WHEN UserId IS NULL THEN 0 ELSE 1 END FROM Notifications WITH (UPDLOCK)
              WHERE Id=@notificationId AND (UserId=@userId OR UserId IS NULL)", args, scope.Transaction);
        if (personal is null) return Failure("NOT_FOUND", "Notification not found.", 404);
        await scope.Connection.ExecuteAsync(personal == 1
            ? "UPDATE Notifications SET IsRead=1, ReadAt=COALESCE(ReadAt,SYSUTCDATETIME()) WHERE Id=@notificationId AND UserId=@userId"
            : @"IF NOT EXISTS (SELECT 1 FROM NotificationReads WHERE UserId=@userId AND NotificationId=@notificationId)
                    INSERT NotificationReads(UserId,NotificationId,ReadAt) VALUES(@userId,@notificationId,SYSUTCDATETIME())",
            args, scope.Transaction);
        await scope.CommitAsync(ct);
        return Success("Marked as read.");
    }

    public sealed record ProviderOptions(int Priority, int RateLimitPerMinute, int CacheTtlMinutes);

    public async Task<ServiceResult> UpdateProviderAsync(long id, ProviderOptions options, CancellationToken ct)
    {
        if (options.Priority is < 1 or > 1000 || options.RateLimitPerMinute is < 1 or > 10000 ||
            options.CacheTtlMinutes is < 0 or > 43200)
            return Failure("PROVIDER_SETTINGS", "Invalid provider limits.", 422);
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var count = await conn.ExecuteAsync(new CommandDefinition(
            @"UPDATE IntegrationProviders SET Priority=@Priority, RateLimitPerMinute=@RateLimitPerMinute,
              CacheTtlMinutes=@CacheTtlMinutes, UpdatedAt=SYSUTCDATETIME() WHERE Id=@id",
            new { id, options.Priority, options.RateLimitPerMinute, options.CacheTtlMinutes }, cancellationToken: ct));
        return count == 1 ? Success("Provider settings saved.") : Failure("NOT_FOUND", "Provider not found.", 404);
    }

    public async Task<ServiceResult<IReadOnlyList<object>>> ListIntegrationsAsync(CancellationToken ct)
    {
        await using var conn = await _dbFactory.OpenConnectionAsync(ct);
        var rows = (await conn.QueryAsync("SELECT Id, Code, Name, Priority, IsEnabled, BaseUrl, RateLimitPerMinute, CacheTtlMinutes FROM IntegrationProviders ORDER BY Priority, Id")).ToList();
        return Success<IReadOnlyList<object>>(rows);
    }
}

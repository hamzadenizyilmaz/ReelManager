using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;
using ReelManager.Services.Authentication;

namespace ReelManager.Services.System;

public sealed record UserEdit(
    [Required, EmailAddress, MaxLength(191)] string Email,
    [Required, MaxLength(191)] string FirstName,
    [Required, MaxLength(191)] string LastName);

public sealed record TemporaryPassword([Required, MinLength(10), MaxLength(256)] string Password);

/// <summary>Account lifecycle for administrators. Nobody can act on an account that holds more rights than their own.</summary>
public sealed class UserAdminService(ITransactionManager transactions, IDbConnectionFactory factory, IOptionsMonitor<SecurityOptions> security) : BaseService
{
    public Task<ServiceResult> UpdateAsync(long actor, long userId, UserEdit edit, CancellationToken ct) =>
        RunAsync(actor, userId, allowSelf: true, async scope =>
        {
            var email = edit.Email.Trim().ToLowerInvariant();
            if (await scope.Connection.ExecuteScalarAsync<int>(
                $@"SELECT COUNT(*) FROM Users WITH (UPDLOCK, HOLDLOCK) WHERE Id <> @userId AND
                   (Email = @email {AuthService.IdentityCollation} OR Username = @email {AuthService.IdentityCollation})", new { userId, email }, scope.Transaction) > 0)
                return Failure("CONFLICT", "Email already in use.", 409);
            await scope.Connection.ExecuteAsync(
                "UPDATE Users SET Email = @email, FirstName = @first, LastName = @last, UpdatedAt = SYSUTCDATETIME() WHERE Id = @userId",
                new { userId, email, first = edit.FirstName.Trim(), last = edit.LastName.Trim() }, scope.Transaction);
            return Success("User updated.");
        }, ct);

    public Task<ServiceResult> SetActiveAsync(long actor, long userId, bool active, CancellationToken ct) =>
        RunAsync(actor, userId, allowSelf: false, async scope =>
        {
            await scope.Connection.ExecuteAsync(
                @"UPDATE Users SET IsActive = @active, SecurityStamp = CONVERT(nvarchar(36), NEWID()), FailedLoginCount = 0,
                      IsLockedOut = 0, LockedOutUntil = NULL, UpdatedAt = SYSUTCDATETIME() WHERE Id = @userId;
                  IF @active = 0 UPDATE ApiKeys SET IsActive = 0 WHERE UserId = @userId;", new { userId, active }, scope.Transaction);
            await AuthService.RevokeCredentialsAsync(scope.Connection, scope.Transaction, userId);
            return Success(active ? "User activated." : "User deactivated.");
        }, ct);

    public Task<ServiceResult> UnlockAsync(long actor, long userId, CancellationToken ct) =>
        RunAsync(actor, userId, allowSelf: true, async scope =>
        {
            await scope.Connection.ExecuteAsync(
                "UPDATE Users SET FailedLoginCount = 0, IsLockedOut = 0, LockedOutUntil = NULL, UpdatedAt = SYSUTCDATETIME() WHERE Id = @userId",
                new { userId }, scope.Transaction);
            return Success("User unlocked.");
        }, ct);

    public Task<ServiceResult> ResetPasswordAsync(long actor, long userId, string password, CancellationToken ct) =>
        !security.CurrentValue.PasswordPolicy.Accepts(password)
            ? Task.FromResult(Failure("WEAK_PASSWORD", "Password does not meet policy.", 422))
            : RunAsync(actor, userId, allowSelf: false, async scope =>
            {
                await scope.Connection.ExecuteAsync(
                    @"UPDATE Users SET PasswordHash = @hash, SecurityStamp = CONVERT(nvarchar(36), NEWID()), MustChangePassword = 1,
                          FailedLoginCount = 0, IsLockedOut = 0, LockedOutUntil = NULL, UpdatedAt = SYSUTCDATETIME() WHERE Id = @userId",
                    new { userId, hash = SecurityHelper.HashPassword(password) }, scope.Transaction);
                await AuthService.RevokeCredentialsAsync(scope.Connection, scope.Transaction, userId);
                return Success("Temporary password set.");
            }, ct);

    /// <summary>For users who lost both their device and their recovery codes.</summary>
    public Task<ServiceResult> ResetMfaAsync(long actor, long userId, CancellationToken ct) =>
        RunAsync(actor, userId, allowSelf: false, async scope =>
        {
            await scope.Connection.ExecuteAsync(
                @"UPDATE Users SET MfaEnabled = 0, MfaSecretProtected = NULL, LastTotpStep = NULL, UpdatedAt = SYSUTCDATETIME() WHERE Id = @userId;
                  DELETE FROM RecoveryCodes WHERE UserId = @userId;", new { userId }, scope.Transaction);
            await AuthService.RevokeCredentialsAsync(scope.Connection, scope.Transaction, userId);
            return Success("Two-factor authentication removed.");
        }, ct);

    public Task<ServiceResult> EndSessionsAsync(long actor, long userId, CancellationToken ct) =>
        RunAsync(actor, userId, allowSelf: false, async scope =>
        {
            await AuthService.RevokeCredentialsAsync(scope.Connection, scope.Transaction, userId);
            return Success("Sessions ended.");
        }, ct);

    /// <summary>Active sessions of every user. Session identifiers are bearer secrets and are not returned.</summary>
    public async Task<ServiceResult<IReadOnlyList<object>>> ListSessionsAsync(CancellationToken ct)
    {
        await using var conn = await factory.OpenConnectionAsync(ct);
        var rows = await conn.QueryAsync(new CommandDefinition(
            @"SELECT TOP (500) s.Id, s.UserId, u.Username, s.ClientType, s.DeviceName, s.IpAddress, s.CreatedAt, s.LastActivityAt, s.ExpiresAt
              FROM UserSessions s JOIN Users u ON u.Id = s.UserId
              WHERE s.RevokedAt IS NULL AND s.ExpiresAt > SYSUTCDATETIME() ORDER BY s.LastActivityAt DESC, s.Id DESC", cancellationToken: ct));
        return Success<IReadOnlyList<object>>(rows.ToList());
    }

    private async Task<ServiceResult> RunAsync(long actor, long userId, bool allowSelf, Func<IDbTransactionScope, Task<ServiceResult>> change, CancellationToken ct)
    {
        if (actor == userId && !allowSelf) return Failure("SELF_PROTECTION", "Not available for the current account.", 409);
        await using var scope = await transactions.BeginAsync(ct: ct);
        if (await scope.Connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Users WITH (UPDLOCK, HOLDLOCK) WHERE Id = @userId", new { userId }, scope.Transaction) == 0)
            return Failure("NOT_FOUND", "User not found.", 404);
        var allowed = await scope.Connection.ExecuteScalarAsync<int>(
            @"SELECT CASE WHEN EXISTS (SELECT 1 FROM UserRoles ur JOIN Roles r ON r.Id = ur.RoleId WHERE ur.UserId = @actor AND r.Name = N'SuperAdmin')
                OR (NOT EXISTS (SELECT 1 FROM UserRoles ur JOIN Roles r ON r.Id = ur.RoleId WHERE ur.UserId = @userId AND r.Name = N'SuperAdmin')
                    AND NOT EXISTS (
                        SELECT rp.PermissionId FROM RolePermissions rp JOIN UserRoles ur ON ur.RoleId = rp.RoleId WHERE ur.UserId = @userId
                        EXCEPT SELECT rp.PermissionId FROM RolePermissions rp JOIN UserRoles ur ON ur.RoleId = rp.RoleId WHERE ur.UserId = @actor))
              THEN 1 ELSE 0 END", new { actor, userId }, scope.Transaction);
        if (allowed != 1) return Failure("PROTECTED_USER", "Target holds rights the actor lacks.", 403);
        var result = await change(scope);
        if (result.Succeeded) await scope.CommitAsync(ct);
        return result;
    }
}

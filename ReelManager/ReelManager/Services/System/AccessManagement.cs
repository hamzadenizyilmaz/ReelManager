using System.ComponentModel.DataAnnotations;
using ReelManager.Contracts.Database;

namespace ReelManager.Services.System;

public sealed record RoleEdit(
    [Required, MaxLength(80)] string Name,
    [Required, MinLength(1), MaxLength(128)] string[] Permissions,
    string[]? PreviousPermissions = null);

public sealed record RoleAssignment(long RoleId, long? PreviousRoleId);

public sealed partial class SystemAdminService
{
    public async Task<ServiceResult<long>> SaveRoleAsync(long? id, RoleEdit request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        if (name.Length == 0 || request.Permissions.Any(code => !Permissions.All.Any(p => p.Code == code)) ||
            request.Permissions.Distinct().Count() != request.Permissions.Length)
            return Failure<long>("VALIDATION_ERROR", "Select distinct known permissions.", 422);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var db = scope.Connection;
        var tx = scope.Transaction;
        if (id is long existing)
        {
            var role = await db.QuerySingleOrDefaultAsync<(string? Name, bool IsSystem)>(
                "SELECT Name, IsSystem FROM Roles WITH (UPDLOCK,HOLDLOCK) WHERE Id=@existing", new { existing }, tx);
            if (role.Name is null) return Failure<long>("NOT_FOUND", "Role not found.", 404);
            if (role.IsSystem || name != role.Name)
                return Failure<long>("FORBIDDEN", "System roles and role identifiers cannot be edited.", 403);
            var current = await db.QueryAsync<string>(
                @"SELECT p.Code FROM RolePermissions rp JOIN Permissions p ON p.Id=rp.PermissionId
                  WHERE rp.RoleId=@existing", new { existing }, tx);
            if (request.PreviousPermissions is null || !current.ToHashSet().SetEquals(request.PreviousPermissions))
                return Failure<long>("CONCURRENCY_CONFLICT", "Reload the role before editing.", 409);
            await db.ExecuteAsync(@"DELETE FROM RolePermissions WHERE RoleId=@existing;
                UPDATE Roles SET UpdatedAt=SYSUTCDATETIME() WHERE Id=@existing", new { existing }, tx);
        }
        else
        {
            if (await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Roles WITH(UPDLOCK,HOLDLOCK) WHERE Name=@name", new { name }, tx) != 0)
                return Failure<long>("CONFLICT", "Role already exists.", 409);
            id = await db.ExecuteScalarAsync<long>(
                @"INSERT Roles(Name,DisplayName,IsSystem,CreatedAt,UpdatedAt) OUTPUT INSERTED.Id
                  VALUES(@name,@name,0,SYSUTCDATETIME(),SYSUTCDATETIME())", new { name }, tx);
        }
        var inserted = await db.ExecuteAsync(@"INSERT RolePermissions(RoleId, PermissionId)
            SELECT @id,Id FROM Permissions WHERE Code IN @codes", new { id, codes = request.Permissions }, tx);
        if (inserted != request.Permissions.Length)
            return Failure<long>("VALIDATION_ERROR", "Permission unavailable in database.", 422);
        await InvalidateRoleSessionsAsync(scope, id.Value, null);
        await scope.CommitAsync(ct);
        return Success(id.Value);
    }

    public async Task<ServiceResult> DeleteRoleAsync(long id, CancellationToken ct)
    {
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var isSystem = await scope.Connection.ExecuteScalarAsync<bool?>("SELECT IsSystem FROM Roles WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id", new { id }, scope.Transaction);
        if (isSystem is null) return Failure("NOT_FOUND", "Role not found.", 404);
        if (isSystem.Value) return Failure("FORBIDDEN", "System roles cannot be deleted.", 403);
        if (await scope.Connection.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM UserRoles WITH (HOLDLOCK) WHERE RoleId = @id", new { id }, scope.Transaction) > 0)
            return Failure("ROLE_IN_USE", "Role still has users.", 409);
        await scope.Connection.ExecuteAsync("DELETE FROM RolePermissions WHERE RoleId = @id; DELETE FROM Roles WHERE Id = @id;", new { id }, scope.Transaction);
        await scope.CommitAsync(ct);
        return Success("Role deleted.");
    }

    public async Task<ServiceResult> AssignRoleAsync(long actor, long userId, RoleAssignment req, CancellationToken ct)
    {
        if (actor == userId) return Failure("FORBIDDEN", "Self-assignment is unavailable.", 403);
        await using var scope = await _txManager.BeginAsync(ct: ct);
        var db = scope.Connection;
        var tx = scope.Transaction;
        if (await db.ExecuteScalarAsync<int>("SELECT COUNT(*) FROM Users WITH (UPDLOCK,HOLDLOCK) WHERE Id=@userId", new { userId }, tx) == 0)
            return Failure("NOT_FOUND", "User not found.", 404);
        var roles = (await db.QueryAsync<(long Id, string Name)>(@"SELECT r.Id,r.Name FROM UserRoles ur WITH(UPDLOCK,HOLDLOCK)
            JOIN Roles r ON r.Id=ur.RoleId WHERE ur.UserId=@userId", new {userId}, tx)).ToList();
        if (roles.Any(r => r.Name == "SuperAdmin"))
            return Failure("FORBIDDEN", "Protected administrator account.", 403);
        if (roles.Count > 1 || roles.Select(r => (long?)r.Id).SingleOrDefault() != req.PreviousRoleId)
            return Failure("CONCURRENCY_CONFLICT", "Reload user assignments.", 409);
        var allowed = await db.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM Roles WITH(HOLDLOCK) WHERE Id=@RoleId AND Name <> N'SuperAdmin'", req, tx);
        if (allowed != 1) return Failure("VALIDATION_ERROR", "Select a non-root role.", 422);
        if (req.PreviousRoleId == req.RoleId) return Success("No role change.");
        await db.ExecuteAsync(@"DELETE FROM UserRoles WHERE UserId=@userId;
            INSERT UserRoles(UserId,RoleId,AssignedAt) VALUES(@userId,@RoleId,SYSUTCDATETIME())", new { userId, req.RoleId }, tx);
        await InvalidateRoleSessionsAsync(scope, req.RoleId, userId);
        await scope.CommitAsync(ct);
        return Success("Role updated.");
    }

    private static Task InvalidateRoleSessionsAsync(IDbTransactionScope scope, long roleId, long? userId) =>
        scope.Connection.ExecuteAsync(
            @"DECLARE @changed TABLE(Id BIGINT PRIMARY KEY);
              INSERT @changed SELECT UserId FROM UserRoles WHERE RoleId=@roleId AND (@userId IS NULL OR UserId=@userId);
              UPDATE Users SET SecurityStamp=CONVERT(nvarchar(36),NEWID()), UpdatedAt=SYSUTCDATETIME()
                  WHERE Id IN (SELECT Id FROM @changed);
              UPDATE RefreshTokens SET RevokedAt=SYSUTCDATETIME() WHERE RevokedAt IS NULL AND UserId IN (SELECT Id FROM @changed);
              UPDATE UserSessions SET RevokedAt=SYSUTCDATETIME() WHERE RevokedAt IS NULL AND UserId IN (SELECT Id FROM @changed);
              UPDATE ApiKeys SET IsActive=0 WHERE UserId IN (SELECT Id FROM @changed);",
            new { roleId, userId }, scope.Transaction);
}

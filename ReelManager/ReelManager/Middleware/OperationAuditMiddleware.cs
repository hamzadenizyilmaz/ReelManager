using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;
using ReelManager.Infrastructure.SignalR;

namespace ReelManager.Middleware;

/// <summary>
/// Records every state-changing API call, including denied and failed ones, plus backup and data downloads.
/// Runs outside the exception handler so the final status and catalog code are known.
/// </summary>
public sealed class OperationAuditMiddleware(RequestDelegate next, ILogger<OperationAuditMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, IDbConnectionFactory dbFactory, IAppSettingsService settings, IOptionsMonitor<SecurityOptions> securityOptions,
        StockAnnouncer announcer)
    {
        await next(context);
        announcer.Observe(context);

        if (!settings.IsInstalled || !securityOptions.CurrentValue.EnableAuditLogging || !ShouldRecord(context)) return;

        var method = context.Request.Method;
        try
        {
            var userIdRaw = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
            long? userId = long.TryParse(userIdRaw, out var parsed) ? parsed : null;
            var segments = context.Request.Path.Value?.Trim('/').Split('/') ?? [];
            var entityType = segments.Length >= 2 ? segments[1] : "api";

            await using var conn = await dbFactory.OpenConnectionAsync(CancellationToken.None);
            await conn.ExecuteAsync(
                @"INSERT INTO AuditLogs (UserId, Action, EntityType, EntityId, Method, Path, StatusCode, IpAddress, UserAgent, CorrelationId, ErrorCode, CreatedAt)
                  VALUES (@UserId, @Action, @EntityType, @EntityId, @Method, @Path, @StatusCode, @IpAddress, @UserAgent, @CorrelationId, @ErrorCode, SYSUTCDATETIME())",
                new
                {
                    UserId = userId,
                    Action = Clip($"{method} {entityType}", 191),
                    EntityType = Clip(entityType, 191),
                    EntityId = segments.Length >= 3 ? Clip(segments[2], 191) : null,
                    Method = Clip(method, 191),
                    Path = Clip(context.Request.Path.Value, 1000),
                    context.Response.StatusCode,
                    IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = Clip(context.Request.Headers.UserAgent.ToString(), 500),
                    CorrelationId = context.Items["CorrelationId"]?.ToString(),
                    ErrorCode = context.Items["ErrorCode"] as string
                });
        }
        catch (Exception ex)
        {
            // The operation itself is already committed. The missing trail must be visible to the operator.
            logger.LogError(ex, "AUDIT_WRITE_FAILED {Method} {Path} {StatusCode}", method, context.Request.Path.Value, context.Response.StatusCode);
        }
    }

    internal static bool ShouldRecord(HttpContext context)
    {
        var request = context.Request;
        var status = context.Response.StatusCode;
        if (!request.Path.StartsWithSegments("/api") || request.Path.StartsWithSegments("/api/installer")) return false;
        // Throttled and maintenance responses carry no operation. Recording them would let a client flood the table.
        if (status is 429 or 503) return false;
        var signedIn = context.User.Identity?.IsAuthenticated == true;
        if (status == 401 && !signedIn) return false;
        if (status >= 500) return true;
        if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method) && !HttpMethods.IsOptions(request.Method))
            return signedIn || request.Path.StartsWithSegments("/api/auth");
        return signedIn && (request.Path.StartsWithSegments("/api/export") ||
            (request.Path.StartsWithSegments("/api/backup") && request.Path.Value!.EndsWith("/download", StringComparison.OrdinalIgnoreCase)));
    }

    private static string? Clip(string? value, int length) =>
        value is null || value.Length <= length ? value : value[..length];
}

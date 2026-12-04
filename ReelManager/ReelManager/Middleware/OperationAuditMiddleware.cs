using ReelManager.Contracts.Configuration;
using ReelManager.Contracts.Database;

namespace ReelManager.Middleware;

public sealed class OperationAuditMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<OperationAuditMiddleware> _logger;

    public OperationAuditMiddleware(RequestDelegate next, ILogger<OperationAuditMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context, IDbConnectionFactory dbFactory, IAppSettingsService settings, IOptionsMonitor<SecurityOptions> securityOptions)
    {
        await _next(context);

        if (!settings.IsInstalled || !securityOptions.CurrentValue.EnableAuditLogging) return;
        if (!context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)) return;

        var method = context.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
            return;

        if (context.Request.Path.StartsWithSegments("/api/installer", StringComparison.OrdinalIgnoreCase))
            return;

        try
        {
            var userIdRaw = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
            long? userId = long.TryParse(userIdRaw, out var parsed) ? parsed : null;

            var segments = context.Request.Path.Value?.Trim('/').Split('/') ?? Array.Empty<string>();
            var entityType = segments.Length >= 2 ? segments[1] : "api";
            var entityId = segments.Length >= 3 ? segments[2] : null;

            await using var conn = await dbFactory.OpenConnectionAsync();
            await conn.ExecuteAsync(
                @"INSERT INTO AuditLogs (UserId, Action, EntityType, EntityId, Method, Path, StatusCode, IpAddress, UserAgent, CorrelationId, CreatedAt)
                  VALUES (@UserId, @Action, @EntityType, @EntityId, @Method, @Path, @StatusCode, @IpAddress, @UserAgent, @CorrelationId, @CreatedAt)",
                new
                {
                    UserId = userId,
                    Action = $"{method} {entityType}",
                    EntityType = entityType,
                    EntityId = entityId,
                    Method = method,
                    Path = context.Request.Path.Value,
                    StatusCode = context.Response.StatusCode,
                    IpAddress = context.Connection.RemoteIpAddress?.ToString(),
                    UserAgent = context.Request.Headers.UserAgent.ToString(),
                    CorrelationId = context.Items["CorrelationId"]?.ToString(),
                    CreatedAt = DateTime.UtcNow
                });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Audit log write failed for {Method} {Path}", method, context.Request.Path.Value);
        }
    }
}

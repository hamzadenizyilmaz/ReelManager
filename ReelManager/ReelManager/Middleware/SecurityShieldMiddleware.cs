namespace ReelManager.Middleware;

public sealed class SecurityShieldMiddleware
{
    private static readonly string[] BlockedPaths =
    {
        "/.env", "/.git", "/wp-admin", "/wp-login", "/phpmyadmin", "/.htaccess", "/.aws", "/actuator",
        "/appsettings.json", "/wwwroot/appsettings.json", "/api/appsettings.json",
        "/keys/", "/data/", "/backups/"
    };

    private readonly RequestDelegate _next;
    private readonly IOptionsMonitor<SecurityOptions> _options;

    public SecurityShieldMiddleware(RequestDelegate next, IOptionsMonitor<SecurityOptions> options)
    {
        _next = next;
        _options = options;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (!_options.CurrentValue.EnableSecurityShield)
        {
            await _next(context);
            return;
        }

        if (HttpMethods.IsTrace(context.Request.Method) ||
            string.Equals(context.Request.Method, "TRACK", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status405MethodNotAllowed;
            return;
        }

        var rawPath = context.Request.Path.Value ?? string.Empty;
        var decodedPath = Uri.UnescapeDataString(rawPath).Replace('\\', '/');
        var normalized = decodedPath.EndsWith('/') ? decodedPath : decodedPath + "/";

        if (decodedPath.Contains("..", StringComparison.Ordinal))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        foreach (var blocked in BlockedPaths)
        {
            if (decodedPath.Contains(blocked, StringComparison.OrdinalIgnoreCase) ||
                normalized.StartsWith(blocked, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }
        }

        await _next(context);
    }
}

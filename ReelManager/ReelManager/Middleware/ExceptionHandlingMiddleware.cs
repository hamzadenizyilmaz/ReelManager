namespace ReelManager.Middleware;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _env;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            context.Response.StatusCode = 499;
        }
        catch (DomainException ex)
        {
            _logger.LogWarning(ex, "Domain error {Code}: {Message}", ex.Code, ex.Message);
            await WriteErrorAsync(context, ex.StatusCode, ex.Code, ex.Message, ex.Errors);
        }
        catch (BadHttpRequestException ex)
        {
            await WriteErrorAsync(context, ex.StatusCode, "BAD_REQUEST", ex.Message, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            var detail = _env.IsDevelopment() ? ex.Message : "An unexpected internal error occurred.";
            await WriteErrorAsync(context, StatusCodes.Status500InternalServerError, "INTERNAL_ERROR", detail, null);
        }
    }

    private static async Task WriteErrorAsync(
        HttpContext context,
        int statusCode,
        string code,
        string detail,
        IReadOnlyList<string>? errors)
    {
        if (context.Response.HasStarted) return;

        context.Response.Clear();
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";

        var payload = new ErrorResponse
        {
            Title = statusCode switch
            {
                400 => "Bad Request",
                401 => "Unauthorized",
                403 => "Forbidden",
                404 => "Not Found",
                409 => "Conflict",
                422 => "Validation Failed",
                429 => "Too Many Requests",
                503 => "Service Unavailable",
                _ => "Internal Server Error"
            },
            Status = statusCode,
            Detail = detail,
            Instance = context.Request.Path,
            Code = code,
            CorrelationId = context.Items["CorrelationId"]?.ToString() ?? context.TraceIdentifier,
            Errors = errors is { Count: > 0 } ? errors : null
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonDefaults.Web));
    }
}

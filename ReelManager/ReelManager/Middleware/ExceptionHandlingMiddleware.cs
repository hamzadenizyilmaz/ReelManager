using Microsoft.Data.SqlClient;

namespace ReelManager.Middleware;

public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        catch (Exception ex) when (context.RequestAborted.IsCancellationRequested && ex is OperationCanceledException or SqlException or IOException)
        {
            if (!context.Response.HasStarted) context.Response.StatusCode = 499;
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            var (status, code) = Map(ex);
            // Details stay in the server log. Clients receive the catalog text and the correlation id.
            if (status >= 500)
                logger.LogError(ex, "Request failed {Code} {Method} {Path}", code, context.Request.Method, context.Request.Path.Value);
            else
                logger.LogWarning("Request rejected {Code} {ExceptionType} {SqlError} {Path}", code, ex.GetType().Name, (ex as SqlException)?.Number, context.Request.Path.Value);
            context.Response.Clear();
            await ErrorCatalog.WriteAsync(context, code, status, (ex as DomainException)?.Errors);
        }
    }

    internal static (int Status, string Code) Map(Exception ex) => ex switch
    {
        DomainException domain => (domain.StatusCode, domain.Code),
        BadHttpRequestException { StatusCode: 413 } => (413, "TOO_LARGE"),
        BadHttpRequestException => (400, "BAD_REQUEST"),
        InvalidDataException when ex.Message.Contains("length limit", StringComparison.OrdinalIgnoreCase) => (413, "TOO_LARGE"),
        SqlException { Number: 2601 or 2627 or 547 } => (409, "CONFLICT"),
        SqlException { Number: 1205 or 3960 or 1222 } => (409, "CONCURRENCY_CONFLICT"),
        // Truncation, numeric overflow and missing values are input problems, not server faults.
        SqlException { Number: 2628 or 8152 or 8115 or 220 or 515 or 242 } => (422, "VALIDATION_ERROR"),
        OverflowException => (422, "INVALID_QTY"),
        SqlException { Number: -2 or -1 or 2 or 20 or 53 or 64 or 121 or 233 or 924 or 942 or 945 or 4060 or 10053 or 10054 or 10060 or 10061 or 11001 or 18456 or 40197 or 40501 or 40613 } => (503, "DATABASE_UNAVAILABLE"),
        _ => (500, "INTERNAL_ERROR")
    };
}

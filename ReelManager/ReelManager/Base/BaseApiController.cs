namespace ReelManager.Base;

[ApiController]
[Produces("application/json")]
public abstract class BaseApiController : ControllerBase
{
    protected string CorrelationId => HttpContext.Items["CorrelationId"]?.ToString() ?? HttpContext.TraceIdentifier;

    protected long? CurrentUserId
    {
        get
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
            return long.TryParse(raw, out var id) ? id : null;
        }
    }

    protected string? CurrentUserEmail => User.FindFirstValue(ClaimTypes.Email);

    protected string ClientIp => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    protected string UserAgent => Request.Headers.UserAgent.ToString();

    protected IActionResult FromResult<T>(ServiceResult<T> result)
    {
        if (result.Succeeded)
        {
            return StatusCode(result.StatusCode, ApiResponse<T>.Ok(result.Data!, result.Message, CorrelationId));
        }

        return FailureResponse(result.Code, result.StatusCode, result.Errors);
    }

    protected IActionResult FromResult(ServiceResult result)
    {
        if (result.Succeeded)
        {
            return StatusCode(result.StatusCode, ApiResponse.Ok(result.Message, CorrelationId));
        }

        return FailureResponse(result.Code, result.StatusCode, result.Errors);
    }

    protected ObjectResult FailureResponse(string? code, int status, IReadOnlyList<string>? errors = null)
    {
        var error = ErrorCatalog.Create(HttpContext, code, status, errors);
        return new ObjectResult(error) { StatusCode = error.Status, ContentTypes = { "application/problem+json" } };
    }
}

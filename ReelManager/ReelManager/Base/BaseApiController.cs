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

        return StatusCode(result.StatusCode, new ErrorResponse
        {
            Title = result.Message ?? "Request failed.",
            Status = result.StatusCode,
            Detail = result.Message,
            Instance = Request.Path,
            Code = result.Code ?? "REQUEST_FAILED",
            CorrelationId = CorrelationId,
            Errors = result.Errors.Count > 0 ? result.Errors : null
        });
    }

    protected IActionResult FromResult(ServiceResult result)
    {
        if (result.Succeeded)
        {
            return StatusCode(result.StatusCode, ApiResponse.Ok(result.Message, CorrelationId));
        }

        return StatusCode(result.StatusCode, new ErrorResponse
        {
            Title = result.Message ?? "Request failed.",
            Status = result.StatusCode,
            Detail = result.Message,
            Instance = Request.Path,
            Code = result.Code ?? "REQUEST_FAILED",
            CorrelationId = CorrelationId,
            Errors = result.Errors.Count > 0 ? result.Errors : null
        });
    }
}

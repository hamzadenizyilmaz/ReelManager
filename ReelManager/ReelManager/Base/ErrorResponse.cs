namespace ReelManager.Base;

/// <summary>
/// RFC 9457 Problem Details compatible error response contract.
/// </summary>
public sealed class ErrorResponse
{
    public string Type { get; init; } = "about:blank";
    public string Title { get; init; } = "An error occurred.";
    public int Status { get; init; } = 500;
    public string? Detail { get; init; }
    public string? Instance { get; init; }
    public string Code { get; init; } = "INTERNAL_ERROR";
    public string ErrorCode { get; init; } = "RM-SYS-0001";
    public string? CorrelationId { get; init; }
    public IReadOnlyList<string>? Errors { get; set; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

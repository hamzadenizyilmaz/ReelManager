namespace ReelManager.Base;

/// <summary>
/// RFC 7807 Problem Details compatible error response contract.
/// </summary>
public sealed class ErrorResponse
{
    public string Type { get; init; } = "about:blank";
    public string Title { get; init; } = "An error occurred.";
    public int Status { get; init; } = 500;
    public string? Detail { get; init; }
    public string? Instance { get; init; }
    public string Code { get; init; } = "INTERNAL_ERROR";
    public string? CorrelationId { get; init; }
    public IReadOnlyList<string>? Errors { get; init; }
    public DateTime Timestamp { get; init; } = DateTime.UtcNow;
}

namespace ReelManager.Base;

public sealed class ServiceResult
{
    public bool Succeeded { get; init; }
    public string? Code { get; init; }
    public string? Message { get; init; }
    public int StatusCode { get; init; } = 200;
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static ServiceResult Ok(string? message = null) =>
        new() { Succeeded = true, Message = message, StatusCode = 200 };

    public static ServiceResult Fail(string code, string message, int statusCode = 400, IEnumerable<string>? errors = null) =>
        new()
        {
            Succeeded = false,
            Code = code,
            Message = message,
            StatusCode = statusCode,
            Errors = errors?.ToArray() ?? Array.Empty<string>()
        };
}

public sealed class ServiceResult<T>
{
    public bool Succeeded { get; init; }
    public T? Data { get; init; }
    public string? Code { get; init; }
    public string? Message { get; init; }
    public int StatusCode { get; init; } = 200;
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static ServiceResult<T> Ok(T data, string? message = null, int statusCode = 200) =>
        new() { Succeeded = true, Data = data, Message = message, StatusCode = statusCode };

    public static ServiceResult<T> Created(T data, string? message = null) =>
        new() { Succeeded = true, Data = data, Message = message, StatusCode = 201 };

    public static ServiceResult<T> Fail(string code, string message, int statusCode = 400, IEnumerable<string>? errors = null) =>
        new()
        {
            Succeeded = false,
            Code = code,
            Message = message,
            StatusCode = statusCode,
            Errors = errors?.ToArray() ?? Array.Empty<string>()
        };
}

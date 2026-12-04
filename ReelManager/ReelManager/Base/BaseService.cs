namespace ReelManager.Base;

public abstract class BaseService
{
    protected static ServiceResult<T> Success<T>(T data, string? message = null) =>
        ServiceResult<T>.Ok(data, message);

    protected static ServiceResult<T> Created<T>(T data, string? message = null) =>
        ServiceResult<T>.Created(data, message);

    protected static ServiceResult<T> Failure<T>(string code, string message, int statusCode = 400, IEnumerable<string>? errors = null) =>
        ServiceResult<T>.Fail(code, message, statusCode, errors);

    protected static ServiceResult Success(string? message = null) =>
        ServiceResult.Ok(message);

    protected static ServiceResult Failure(string code, string message, int statusCode = 400, IEnumerable<string>? errors = null) =>
        ServiceResult.Fail(code, message, statusCode, errors);
}

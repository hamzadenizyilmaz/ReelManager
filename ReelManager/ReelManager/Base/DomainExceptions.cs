namespace ReelManager.Base;

public class DomainException : Exception
{
    public string Code { get; }
    public int StatusCode { get; }
    public IReadOnlyList<string> Errors { get; }

    public DomainException(string code, string message, int statusCode = 400, IEnumerable<string>? errors = null)
        : base(message)
    {
        Code = code;
        StatusCode = statusCode;
        Errors = errors?.ToArray() ?? Array.Empty<string>();
    }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message, string code = "NOT_FOUND")
        : base(code, message, 404) { }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message, string code = "CONFLICT")
        : base(code, message, 409) { }
}

public sealed class ValidationDomainException : DomainException
{
    public ValidationDomainException(string message, IEnumerable<string>? errors = null, string code = "VALIDATION_ERROR")
        : base(code, message, 422, errors) { }
}

public sealed class ForbiddenException : DomainException
{
    public ForbiddenException(string message = "You do not have permission to perform this action.", string code = "FORBIDDEN")
        : base(code, message, 403) { }
}

public sealed class UnauthorizedDomainException : DomainException
{
    public UnauthorizedDomainException(string message = "Authentication is required.", string code = "UNAUTHORIZED")
        : base(code, message, 401) { }
}

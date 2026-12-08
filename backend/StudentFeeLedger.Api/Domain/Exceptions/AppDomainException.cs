namespace StudentFeeLedger.Api.Domain.Exceptions;

/// <summary>
/// Base exception for domain and application rule violations with explicit HTTP status mapping.
/// </summary>
public abstract class AppDomainException : Exception
{
    protected AppDomainException(
        int statusCode,
        string errorCode,
        string message,
        object? details = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
        Details = details;
    }

    public int StatusCode { get; }
    public string ErrorCode { get; }
    public object? Details { get; }
}

public sealed class ValidationAppException : AppDomainException
{
    public ValidationAppException(string errorCode, string message, object? details = null)
        : base(StatusCodes.Status400BadRequest, errorCode, message, details)
    {
    }
}

public sealed class NotFoundAppException : AppDomainException
{
    public NotFoundAppException(string errorCode, string message, object? details = null)
        : base(StatusCodes.Status404NotFound, errorCode, message, details)
    {
    }
}

public sealed class ConflictAppException : AppDomainException
{
    public ConflictAppException(string errorCode, string message, object? details = null)
        : base(StatusCodes.Status409Conflict, errorCode, message, details)
    {
    }
}

public sealed class UnprocessableAppException : AppDomainException
{
    public UnprocessableAppException(string errorCode, string message, object? details = null)
        : base(StatusCodes.Status422UnprocessableEntity, errorCode, message, details)
    {
    }
}

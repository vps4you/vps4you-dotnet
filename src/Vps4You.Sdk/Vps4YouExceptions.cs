using System.Text;
using System.Text.Json;

namespace Vps4You.Sdk;

/// <summary>
/// Base exception for all VPS4You API v2 SDK and HTTP errors.
/// Bearer tokens are always redacted from messages and <see cref="ToString"/>.
/// </summary>
public class Vps4YouException : Exception
{
    public int Status { get; }
    public string ErrorCode { get; }
    public string? RequestId { get; }
    public JsonElement? Details { get; }
    public TimeSpan? RetryAfter { get; }

    public Vps4YouException(
        string message,
        int status = 0,
        string errorCode = "sdk_error",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        : base(Redactor.RedactString(message), innerException)
    {
        Status = status;
        ErrorCode = string.IsNullOrEmpty(errorCode) ? "sdk_error" : Redactor.RedactString(errorCode);
        RequestId = requestId is null ? null : Redactor.RedactString(requestId);
        Details = details;
        RetryAfter = retryAfter;
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append(GetType().Name).Append('{');
        if (Status > 0)
        {
            sb.Append("Status=").Append(Status).Append(", ");
        }
        sb.Append("ErrorCode='").Append(Redactor.RedactString(ErrorCode)).Append('\'');
        if (!string.IsNullOrEmpty(RequestId))
        {
            sb.Append(", RequestId='").Append(Redactor.RedactString(RequestId)).Append('\'');
        }
        if (!string.IsNullOrEmpty(Message))
        {
            sb.Append(", Message='").Append(Redactor.RedactString(Message)).Append('\'');
        }
        sb.Append('}');
        return sb.ToString();
    }

    public static Vps4YouException FromStatus(
        int status,
        string message,
        string errorCode = "api_error",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
    {
        return status switch
        {
            401 or 403 => new AuthenticationException(message, status, errorCode, requestId, details, retryAfter),
            404 => new NotFoundException(message, status, errorCode, requestId, details, retryAfter),
            409 => new ConflictException(message, status, errorCode, requestId, details, retryAfter),
            400 or 422 => new ValidationException(message, status, errorCode, requestId, details, retryAfter),
            429 => new RateLimitException(message, status, errorCode, requestId, details, retryAfter),
            _ => new ApiException(message, status, errorCode, requestId, details, retryAfter),
        };
    }
}

public class AuthenticationException : Vps4YouException
{
    public AuthenticationException(
        string message,
        int status,
        string errorCode = "authentication_error",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
        : base(message, status, errorCode, requestId, details, retryAfter)
    {
    }
}

public class NotFoundException : Vps4YouException
{
    public NotFoundException(
        string message,
        int status = 404,
        string errorCode = "not_found",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
        : base(message, status, errorCode, requestId, details, retryAfter)
    {
    }
}

public class ConflictException : Vps4YouException
{
    public ConflictException(
        string message,
        int status = 409,
        string errorCode = "conflict",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
        : base(message, status, errorCode, requestId, details, retryAfter)
    {
    }
}

public class ValidationException : Vps4YouException
{
    public ValidationException(
        string message,
        int status = 422,
        string errorCode = "validation_error",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
        : base(message, status, errorCode, requestId, details, retryAfter)
    {
    }
}

public class RateLimitException : Vps4YouException
{
    public RateLimitException(
        string message,
        int status = 429,
        string errorCode = "rate_limit_exceeded",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null)
        : base(message, status, errorCode, requestId, details, retryAfter)
    {
    }
}

public class ApiException : Vps4YouException
{
    public ApiException(
        string message,
        int status,
        string errorCode = "api_error",
        string? requestId = null,
        JsonElement? details = null,
        TimeSpan? retryAfter = null,
        Exception? innerException = null)
        : base(message, status, errorCode, requestId, details, retryAfter, innerException)
    {
    }
}

public class NetworkException : Vps4YouException
{
    public NetworkException(
        string message,
        string errorCode = "network_error",
        Exception? innerException = null)
        : base(message, 0, errorCode, null, null, null, innerException)
    {
    }
}

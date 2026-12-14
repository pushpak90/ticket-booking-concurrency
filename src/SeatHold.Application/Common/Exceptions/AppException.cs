namespace SeatHold.Application.Common.Exceptions;

/// <summary>
/// Base exception for application-level errors mapped to RFC 7807 ProblemDetails.
/// </summary>
public abstract class AppException(string title, string detail, int statusCode) : Exception(detail)
{
    public string Title { get; } = title;
    public int StatusCode { get; } = statusCode;
}

public sealed class AppValidationException(IDictionary<string, string[]> errors)
    : AppException("Validation failed", "One or more validation errors occurred.", 400)
{
    public IDictionary<string, string[]> Errors { get; } = errors;
}

public sealed class BadRequestException(string title, string detail)
    : AppException(title, detail, 400);

public sealed class UnauthorizedException(string detail)
    : AppException("Unauthorized", detail, 401);

public sealed class NotFoundException(string detail)
    : AppException("Not found", detail, 404);

public sealed class ConflictException(
    string title,
    string detail,
    IReadOnlyList<Guid>? unavailableSeatIds = null)
    : AppException(title, detail, 409)
{
    public IReadOnlyList<Guid>? UnavailableSeatIds { get; } = unavailableSeatIds;
}

public sealed class UnprocessableEntityException(string title, string detail)
    : AppException(title, detail, 422);

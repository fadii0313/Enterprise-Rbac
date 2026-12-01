namespace EnterpriseRbac.Domain.Exceptions;

public abstract class AppException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

public sealed class NotFoundException(string message) : AppException(message, 404);

public sealed class ForbiddenException(string message) : AppException(message, 403);

public sealed class UnauthorizedException(string message) : AppException(message, 401);

public sealed class ConflictException(string message) : AppException(message, 409);

public sealed class DomainValidationException(string message, IDictionary<string, string[]>? errors = null)
    : AppException(message, 400)
{
    public IDictionary<string, string[]> Errors { get; } =
        errors ?? new Dictionary<string, string[]>();
}

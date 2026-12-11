namespace IAmReady.Domain.Common;

public abstract class DomainException : Exception
{
    public string Code { get; }

    protected DomainException(string message, string code) : base(message)
    {
        Code = code;
    }
}

public sealed class DomainValidationException : DomainException
{
    public IReadOnlyDictionary<string, string[]>? Errors { get; }

    public DomainValidationException(string message, IReadOnlyDictionary<string, string[]>? errors = null)
        : base(message, "validation_error")
    {
        Errors = errors;
    }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string entityName, object key)
        : base($"{entityName} ({key}) was not found.", "not_found")
    {
    }

    public NotFoundException(string message)
        : base(message, "not_found")
    {
    }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message)
        : base(message, "conflict")
    {
    }
}

public sealed class ForbiddenException : DomainException
{
    public ForbiddenException(string message)
        : base(message, "forbidden")
    {
    }
}

public sealed class QuotaExceededException : DomainException
{
    public QuotaExceededException(string message)
        : base(message, "quota_exceeded")
    {
    }
}

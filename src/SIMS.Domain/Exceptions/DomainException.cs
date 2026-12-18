namespace SIMS.Domain.Exceptions;

/// <summary>A business rule was broken (invalid data, forbidden operation, duplicate enrolment...).</summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}

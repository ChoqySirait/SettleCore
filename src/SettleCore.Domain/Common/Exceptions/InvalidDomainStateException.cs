namespace SettleCore.Domain.Common.Exceptions;

public sealed class InvalidDomainStateException : DomainException
{
    public InvalidDomainStateException(string message)
        : base("INVALID_DOMAIN_STATE", message)
    {
    }
}

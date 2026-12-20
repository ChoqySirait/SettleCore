namespace SettleCore.Domain.Common.Exceptions;

public sealed class InvalidMoneyException : DomainException
{
    public InvalidMoneyException(string message)
        : base("INVALID_MONEY", message)
    {
    }
}

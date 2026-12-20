namespace SettleCore.Domain.Common.Exceptions;

public sealed class UnbalancedJournalException : DomainException
{
    public UnbalancedJournalException(string message)
        : base("UNBALANCED_JOURNAL", message)
    {
    }
}

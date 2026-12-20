namespace SettleCore.Domain.Common.Exceptions;

public sealed class CurrencyMismatchException : DomainException
{
    public CurrencyMismatchException(string expectedCurrency, string actualCurrency)
        : base("CURRENCY_MISMATCH", $"Currency mismatch: expected '{expectedCurrency}', but received '{actualCurrency}'.")
    {
    }
}

namespace SettleCore.Domain.Common.Enums;

public enum InvoiceStatus
{
    Unmatched = 1,
    PartiallySettled = 2,
    Matched = 3,
    MatchedWithVariance = 4,
    WrittenOff = 5
}

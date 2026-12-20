using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Domain;

public class StatementFingerprintTests
{
    [Fact]
    public void Create_Should_Produce_Deterministic_64_Char_Lowercase_Sha256_Hash()
    {
        var date = new DateOnly(2026, 12, 19);
        Money amount = Money.Of(99_300m, "IDR");

        StatementFingerprint fp1 = StatementFingerprint.Create(
            PaymentChannel.Qris, "QRIS-TRX-001", date, amount, StatementDirection.Inflow);
        StatementFingerprint fp2 = StatementFingerprint.Create(
            PaymentChannel.Qris, "QRIS-TRX-001", date, amount, StatementDirection.Inflow);

        Assert.Equal(64, fp1.Value.Length);
        Assert.Equal(fp1.Value.ToLowerInvariant(), fp1.Value);
        Assert.Equal(fp1, fp2);
    }

    [Fact]
    public void Create_Should_Normalize_Whitespace_And_Casing_In_Reference()
    {
        var date = new DateOnly(2026, 12, 19);
        Money amount = Money.Of(250_000m, "IDR");

        StatementFingerprint messy = StatementFingerprint.Create(
            PaymentChannel.BankTransfer, "  va   9988   trx  ", date, amount, StatementDirection.Inflow);
        StatementFingerprint clean = StatementFingerprint.Create(
            PaymentChannel.BankTransfer, "VA 9988 TRX", date, amount, StatementDirection.Inflow);

        Assert.Equal(clean, messy);
    }

    [Fact]
    public void Create_Should_Be_Sensitive_To_Amount_And_Date_Changes()
    {
        var baseDate = new DateOnly(2026, 12, 19);
        Money baseAmount = Money.Of(100_000.00m, "IDR");

        StatementFingerprint baseline = StatementFingerprint.Create(
            PaymentChannel.Qris, "REF-100", baseDate, baseAmount, StatementDirection.Inflow);

        StatementFingerprint diffAmount = StatementFingerprint.Create(
            PaymentChannel.Qris, "REF-100", baseDate, Money.Of(100_000.01m, "IDR"), StatementDirection.Inflow);

        StatementFingerprint diffDate = StatementFingerprint.Create(
            PaymentChannel.Qris, "REF-100", baseDate.AddDays(1), baseAmount, StatementDirection.Inflow);

        Assert.NotEqual(baseline, diffAmount);
        Assert.NotEqual(baseline, diffDate);
    }

    [Fact]
    public void Create_Should_Reject_Empty_Reference()
    {
        Assert.Throws<InvalidDomainStateException>(() =>
            StatementFingerprint.Create(
                PaymentChannel.Cash,
                "   ",
                new DateOnly(2026, 12, 19),
                Money.Of(50_000m, "IDR"),
                StatementDirection.Inflow));
    }
}

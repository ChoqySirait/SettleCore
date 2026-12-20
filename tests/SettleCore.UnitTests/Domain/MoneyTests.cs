using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.UnitTests.Domain;

public class MoneyTests
{
    [Theory]
    [InlineData("idr", "IDR")]
    [InlineData(" usd ", "USD")]
    [InlineData("SGD", "SGD")]
    public void Of_Should_Normalize_Valid_Iso4217_Currency(string inputCurrency, string expectedCurrency)
    {
        Money money = Money.Of(150_000m, inputCurrency);

        Assert.Equal(150_000m, money.Amount);
        Assert.Equal(expectedCurrency, money.Currency);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ID")]
    [InlineData("IDRR")]
    [InlineData("123")]
    [InlineData("US$")]
    public void Of_Should_Reject_Invalid_Currency(string invalidCurrency)
    {
        InvalidMoneyException ex = Assert.Throws<InvalidMoneyException>(() => Money.Of(100m, invalidCurrency));
        Assert.Equal("INVALID_MONEY", ex.Code);
    }

    [Fact]
    public void Of_Should_Reject_More_Than_Four_Decimal_Places()
    {
        Assert.Throws<InvalidMoneyException>(() => Money.Of(10.12345m, "USD"));
    }

    [Fact]
    public void Arithmetic_And_Comparisons_Should_Work_For_Matching_Currency()
    {
        Money a = Money.Of(100_000m, "IDR");
        Money b = Money.Of(25_000m, "IDR");
        Money zero = Money.Zero("IDR");

        Assert.Equal(Money.Of(125_000m, "IDR"), a + b);
        Assert.Equal(Money.Of(75_000m, "IDR"), a - b);
        Assert.Equal(Money.Of(-25_000m, "IDR"), b.Negate());
        Assert.Equal(Money.Of(25_000m, "IDR"), b.Negate().Abs());
        Assert.True(a > b);
        Assert.True(b < a);
        Assert.True(a >= b);
        Assert.True(b <= a);
        Assert.True(zero.IsZero);
        Assert.True(a.IsPositive);
        Assert.True(b.Negate().IsNegative);
    }

    [Fact]
    public void Operations_Should_Throw_CurrencyMismatchException_For_Different_Currencies()
    {
        Money idr = Money.Of(100_000m, "IDR");
        Money usd = Money.Of(10m, "USD");

        CurrencyMismatchException addEx = Assert.Throws<CurrencyMismatchException>(() => _ = idr + usd);
        Assert.Equal("CURRENCY_MISMATCH", addEx.Code);
        Assert.Throws<CurrencyMismatchException>(() => _ = idr - usd);
        Assert.Throws<CurrencyMismatchException>(() => _ = idr > usd);
        Assert.Throws<CurrencyMismatchException>(() => _ = idr < usd);
        Assert.Throws<CurrencyMismatchException>(() => _ = idr >= usd);
        Assert.Throws<CurrencyMismatchException>(() => _ = idr <= usd);
    }

    [Fact]
    public void CalculateFee_Should_Compute_Qris_Mdr_PointSeven_Percent_Accurately()
    {
        Money gross = Money.Of(100_000m, "IDR");

        Money fee = gross.CalculateFee(0.007m);

        Assert.Equal(Money.Of(700m, "IDR"), fee);
    }

    [Fact]
    public void CalculateFee_Should_Use_Bankers_Rounding_ToEven()
    {
        Money evenMidpoint = Money.Of(100.05m, "USD");
        Money oddMidpoint = Money.Of(100.15m, "USD");

        // 100.05 * 0.1 = 10.005 -> rounds to even 10.00
        Assert.Equal(Money.Of(10.00m, "USD"), evenMidpoint.CalculateFee(0.1m, decimalPlaces: 2));
        // 100.15 * 0.1 = 10.015 -> rounds to even 10.02
        Assert.Equal(Money.Of(10.02m, "USD"), oddMidpoint.CalculateFee(0.1m, decimalPlaces: 2));
    }

    [Theory]
    [InlineData(-0.001)]
    [InlineData(1.001)]
    public void CalculateFee_Should_Reject_Out_Of_Range_Rate(decimal invalidRate)
    {
        Money amount = Money.Of(100_000m, "IDR");
        Assert.Throws<InvalidMoneyException>(() => amount.CalculateFee(invalidRate));
    }
}

using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Domain.Ledger;

public sealed class Account
{
    public Guid Id { get; }
    public string Code { get; }
    public string Name { get; }
    public AccountType Type { get; }
    public string Currency { get; }
    public bool IsActive { get; private set; }

    public EntrySide NormalBalance => Type is AccountType.Asset or AccountType.Expense
        ? EntrySide.Debit
        : EntrySide.Credit;

    private Account()
    {
        Code = null!;
        Name = null!;
        Currency = null!;
    }

    private Account(Guid id, string code, string name, AccountType type, string currency)
    {
        Id = id;
        Code = code;
        Name = name;
        Type = type;
        Currency = currency;
        IsActive = true;
    }

    public static Account Create(string code, string name, AccountType type, string currency)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            throw new InvalidDomainStateException("Account code cannot be empty or whitespace.");
        }

        if (string.IsNullOrWhiteSpace(name))
        {
            throw new InvalidDomainStateException("Account name cannot be empty or whitespace.");
        }

        string normalizedCurrency = Money.NormalizeCurrency(currency);

        return new Account(
            Guid.NewGuid(),
            code.Trim(),
            name.Trim(),
            type,
            normalizedCurrency);
    }

    /// <summary>
    /// Deactivates the account without deleting it, preserving historical ledger references.
    /// </summary>
    public void Deactivate()
    {
        IsActive = false;
    }
}

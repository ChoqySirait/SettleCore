using SettleCore.Domain.Common.Exceptions;

namespace SettleCore.Application.Reconciliation.Models;

public sealed record ChartOfAccountsMap
{
    public Guid CashBankAccountId { get; }
    public Guid AccountsReceivableAccountId { get; }
    public Guid MdrExpenseAccountId { get; }
    public Guid VarianceIncomeAccountId { get; }
    public Guid WriteOffExpenseAccountId { get; }

    private ChartOfAccountsMap(
        Guid cashBankAccountId,
        Guid accountsReceivableAccountId,
        Guid mdrExpenseAccountId,
        Guid varianceIncomeAccountId,
        Guid writeOffExpenseAccountId)
    {
        CashBankAccountId = cashBankAccountId;
        AccountsReceivableAccountId = accountsReceivableAccountId;
        MdrExpenseAccountId = mdrExpenseAccountId;
        VarianceIncomeAccountId = varianceIncomeAccountId;
        WriteOffExpenseAccountId = writeOffExpenseAccountId;
    }

    public static ChartOfAccountsMap Create(
        Guid cashBankAccountId,
        Guid accountsReceivableAccountId,
        Guid mdrExpenseAccountId,
        Guid varianceIncomeAccountId,
        Guid writeOffExpenseAccountId)
    {
        (string Role, Guid Id)[] roles =
        [
            (nameof(CashBankAccountId), cashBankAccountId),
            (nameof(AccountsReceivableAccountId), accountsReceivableAccountId),
            (nameof(MdrExpenseAccountId), mdrExpenseAccountId),
            (nameof(VarianceIncomeAccountId), varianceIncomeAccountId),
            (nameof(WriteOffExpenseAccountId), writeOffExpenseAccountId)
        ];

        HashSet<Guid> seen = new(roles.Length);
        foreach ((string role, Guid id) in roles)
        {
            if (id == Guid.Empty)
            {
                throw new InvalidDomainStateException($"Chart of accounts '{role}' cannot be empty.");
            }

            if (!seen.Add(id))
            {
                throw new InvalidDomainStateException(
                    $"Chart of accounts contains duplicate account ID '{id}' on '{role}'.");
            }
        }

        return new ChartOfAccountsMap(
            cashBankAccountId,
            accountsReceivableAccountId,
            mdrExpenseAccountId,
            varianceIncomeAccountId,
            writeOffExpenseAccountId);
    }
}

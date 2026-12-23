using Microsoft.EntityFrameworkCore;
using SettleCore.Application.Abstractions;
using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Ledger;

namespace SettleCore.Infrastructure.Persistence.Seeding;

public sealed class ChartOfAccountsSeeder : IChartOfAccountsProvider
{
    public const string CashBankCode = "1010";
    public const string AccountsReceivableCode = "1100";
    public const string VarianceIncomeCode = "4100";
    public const string MdrExpenseCode = "5100";
    public const string WriteOffExpenseCode = "5200";

    private static readonly (string Code, string Name, AccountType Type)[] DefaultAccounts =
    [
        (CashBankCode, "Cash & Bank Settlement", AccountType.Asset),
        (AccountsReceivableCode, "Accounts Receivable - Sales Clearing", AccountType.Asset),
        (VarianceIncomeCode, "Payment Variance Income", AccountType.Revenue),
        (MdrExpenseCode, "Payment Gateway MDR Expense", AccountType.Expense),
        (WriteOffExpenseCode, "Uncollectible Write-Off Expense", AccountType.Expense)
    ];

    private readonly SettleCoreDbContext _dbContext;

    public ChartOfAccountsSeeder(SettleCoreDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public Task<ChartOfAccountsMap> EnsureDefaultChartOfAccountsAsync(CancellationToken cancellationToken = default) =>
        SeedDefaultIdrAccountsAsync(cancellationToken);

    public async Task<ChartOfAccountsMap> SeedDefaultIdrAccountsAsync(CancellationToken cancellationToken = default)
    {
        List<Account> existingAccounts = await _dbContext.Accounts
            .Where(a => DefaultAccounts.Select(d => d.Code).Contains(a.Code))
            .ToListAsync(cancellationToken);

        Dictionary<string, Account> byCode = existingAccounts.ToDictionary(a => a.Code, StringComparer.Ordinal);
        bool addedAny = false;

        foreach ((string code, string name, AccountType type) in DefaultAccounts)
        {
            if (byCode.ContainsKey(code))
            {
                continue;
            }

            var account = Account.Create(code, name, type, "IDR");
            await _dbContext.Accounts.AddAsync(account, cancellationToken);
            byCode[code] = account;
            addedAny = true;
        }

        if (addedAny)
        {
            await _dbContext.SaveChangesAsync(cancellationToken);
        }

        return ChartOfAccountsMap.Create(
            byCode[CashBankCode].Id,
            byCode[AccountsReceivableCode].Id,
            byCode[MdrExpenseCode].Id,
            byCode[VarianceIncomeCode].Id,
            byCode[WriteOffExpenseCode].Id);
    }
}

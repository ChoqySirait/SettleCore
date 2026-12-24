using SettleCore.Application.Reconciliation.Models;
using SettleCore.Domain.Common.Enums;
using SettleCore.Domain.Common.Exceptions;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;
using SettleCore.Domain.ValueObjects;

namespace SettleCore.Application.Ledger;

public sealed class ReconciliationJournalFactory
{
    public JournalEntry CreateSettlementJournal(
        ReconciliationMatch match,
        ChartOfAccountsMap accounts,
        DateTimeOffset postedAtUtc,
        Guid? shortfallExpenseAccountId = null)
    {
        ArgumentNullException.ThrowIfNull(match);
        ArgumentNullException.ThrowIfNull(accounts);

        string referenceCode = $"STL-{match.Id.ToString("N")[..12].ToUpperInvariant()}";
        string description = $"Settlement ({match.Strategy}) for {match.InvoiceIds.Count} invoice(s)";

        List<JournalLine> lines;

        if (match.Strategy == MatchStrategy.PartialSettlement)
        {
            lines =
            [
                JournalLine.Debit(accounts.CashBankAccountId, match.ActualSettledAmount, "Partial settlement received"),
                JournalLine.Credit(accounts.AccountsReceivableAccountId, match.ActualSettledAmount, "Partial AR reduction")
            ];
        }
        else if (match.VarianceAmount.IsZero)
        {
            lines =
            [
                JournalLine.Debit(accounts.CashBankAccountId, match.ActualSettledAmount, "Exact settlement received"),
                JournalLine.Credit(accounts.AccountsReceivableAccountId, match.ExpectedGrossTotal, "Clear AR balance")
            ];
        }
        else if (match.VarianceAmount.IsNegative)
        {
            Guid expenseAccountId = shortfallExpenseAccountId ?? accounts.MdrExpenseAccountId;
            string expenseMemo = expenseAccountId == accounts.WriteOffExpenseAccountId
                ? "Manual resolution shortfall / write-off"
                : "Gateway MDR / fee deduction";

            lines =
            [
                JournalLine.Debit(accounts.CashBankAccountId, match.ActualSettledAmount, "Net settlement received"),
                JournalLine.Debit(expenseAccountId, match.VarianceAmount.Abs(), expenseMemo),
                JournalLine.Credit(accounts.AccountsReceivableAccountId, match.ExpectedGrossTotal, "Clear gross AR balance")
            ];
        }
        else
        {
            lines =
            [
                JournalLine.Debit(accounts.CashBankAccountId, match.ActualSettledAmount, "Settlement with positive variance"),
                JournalLine.Credit(accounts.AccountsReceivableAccountId, match.ExpectedGrossTotal, "Clear gross AR balance"),
                JournalLine.Credit(accounts.VarianceIncomeAccountId, match.VarianceAmount, "Unique payment code / positive variance")
            ];
        }

        return JournalEntry.Post(referenceCode, description, postedAtUtc, lines);
    }

    public JournalEntry CreateWriteOffJournal(
        InternalInvoice invoice,
        Money writeOffAmount,
        string reason,
        ChartOfAccountsMap accounts,
        DateTimeOffset postedAtUtc)
    {
        ArgumentNullException.ThrowIfNull(invoice);
        ArgumentNullException.ThrowIfNull(accounts);

        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new InvalidDomainStateException("A non-empty reason is required to create a write-off journal.");
        }

        if (!writeOffAmount.IsPositive)
        {
            throw new InvalidMoneyException("Write-off amount must be strictly positive.");
        }

        invoice.GrossAmount.EnsureSameCurrency(writeOffAmount);

        string referenceCode = $"WO-{invoice.InvoiceNumber}";
        string description = $"Write-off invoice {invoice.InvoiceNumber}: {reason.Trim()}";

        JournalLine[] lines =
        [
            JournalLine.Debit(accounts.WriteOffExpenseAccountId, writeOffAmount, reason),
            JournalLine.Credit(accounts.AccountsReceivableAccountId, writeOffAmount, $"Write-off AR {invoice.InvoiceNumber}")
        ];

        return JournalEntry.Post(referenceCode, description, postedAtUtc, lines);
    }
}

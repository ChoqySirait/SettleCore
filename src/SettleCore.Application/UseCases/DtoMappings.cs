using SettleCore.Application.DTOs;
using SettleCore.Domain.Ledger;
using SettleCore.Domain.Reconciliation;

namespace SettleCore.Application.UseCases;

internal static class DtoMappings
{
    public static InternalInvoiceDto ToDto(this InternalInvoice invoice) => new(
        invoice.Id,
        invoice.InvoiceNumber,
        invoice.Channel,
        invoice.GrossAmount.Amount,
        invoice.SettledAmount.Amount,
        invoice.RemainingAmount.Amount,
        invoice.GrossAmount.Currency,
        invoice.IssuedAtUtc,
        invoice.Status,
        invoice.ResolutionReason,
        invoice.Description);

    public static ExternalStatementLineDto ToDto(this ExternalStatementLine line) => new(
        line.Id,
        line.Channel,
        line.ExternalReference,
        line.ValueDate,
        line.Amount.Amount,
        line.Amount.Currency,
        line.Direction,
        line.MatchStatus,
        line.Fingerprint.Value,
        line.DisputeReason);

    public static ReconciliationMatchDto ToDto(this ReconciliationMatch match) => new(
        match.Id,
        match.StatementLineId,
        match.InvoiceIds,
        match.Strategy,
        match.ExpectedGrossTotal.Amount,
        match.ActualSettledAmount.Amount,
        match.VarianceAmount.Amount,
        match.ActualSettledAmount.Currency,
        match.JournalEntryId,
        match.MatchedAtUtc,
        match.Notes);

    public static JournalEntryDto ToDto(this JournalEntry entry)
    {
        string currency = entry.Lines.Count > 0 ? entry.Lines[0].Amount.Currency : "IDR";
        IReadOnlyList<JournalLineDto> lines = entry.Lines
            .Select(l => new JournalLineDto(l.AccountId, l.Side, l.Amount.Amount, l.Amount.Currency, l.Memo))
            .ToArray()
            .AsReadOnly();

        return new JournalEntryDto(
            entry.Id,
            entry.ReferenceCode,
            entry.PostedAtUtc,
            entry.Description,
            entry.ReversesEntryId,
            entry.IsReversal,
            entry.TotalDebits.Amount,
            entry.TotalCredits.Amount,
            currency,
            lines);
    }
}

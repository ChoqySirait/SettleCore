import { useEffect, useMemo, useState } from 'react';
import { getDisputes, resolveDispute } from '../api/client';
import type { DisputeQueueItemDto, ShortfallAccountCode } from '../api/types';
import {
  formatChannelLabel,
  formatCurrency,
  formatDateOnly,
  formatLocalTimestamp,
} from '../lib/format';
import { buildResolutionJournalPreview } from '../utils/journalPreview';
import { CopyableMono } from '../components/ui/CopyableMono';
import { ErrorBanner } from '../components/ui/ErrorBanner';
import { MoneyCell } from '../components/ui/MoneyCell';
import { SkeletonTable } from '../components/ui/SkeletonBlock';
import { StatusIndicator } from '../components/ui/StatusIndicator';

interface DisputesPageProps {
  refreshVersion: number;
  onResolved: () => void;
  onNotify: (tone: 'neutral' | 'success' | 'error', message: string) => void;
}

export function DisputesPage({ refreshVersion, onResolved, onNotify }: DisputesPageProps) {
  const [queue, setQueue] = useState<DisputeQueueItemDto[]>([]);
  const [selectedStatementId, setSelectedStatementId] = useState<string | null>(null);
  const [selectedInvoiceIds, setSelectedInvoiceIds] = useState<Set<string>>(new Set());
  const [shortfallAccountCode, setShortfallAccountCode] = useState<ShortfallAccountCode>('5200');
  const [auditReason, setAuditReason] = useState('');
  const [loading, setLoading] = useState(true);
  const [isResolving, setIsResolving] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);

    getDisputes()
      .then((items) => {
        if (!active) return;
        setQueue(items);
        if (items.length > 0) {
          const stillExists = items.some((q) => q.statement.id === selectedStatementId);
          if (!stillExists) {
            setSelectedStatementId(items[0].statement.id);
            setSelectedInvoiceIds(new Set());
            setShortfallAccountCode('5200');
            setAuditReason('');
          }
        } else {
          setSelectedStatementId(null);
          setSelectedInvoiceIds(new Set());
        }
      })
      .catch((err) => {
        if (active) setError(err);
      })
      .finally(() => {
        if (active) setLoading(false);
      });

    return () => {
      active = false;
    };
  }, [refreshVersion, selectedStatementId]);

  const activeItem = useMemo(
    () => queue.find((item) => item.statement.id === selectedStatementId) ?? queue[0] ?? null,
    [queue, selectedStatementId],
  );

  const selectedExpectedGross = useMemo(() => {
    if (!activeItem) return 0;
    return activeItem.candidateInvoices
      .filter((c) => selectedInvoiceIds.has(c.invoiceId))
      .reduce((sum, c) => sum + c.remainingAmount, 0);
  }, [activeItem, selectedInvoiceIds]);

  const preview = useMemo(() => {
    if (!activeItem || selectedInvoiceIds.size === 0) return null;
    return buildResolutionJournalPreview(
      selectedExpectedGross,
      activeItem.statement.amount,
      shortfallAccountCode,
    );
  }, [activeItem, selectedExpectedGross, selectedInvoiceIds.size, shortfallAccountCode]);

  const toggleInvoice = (invoiceId: string) => {
    setSelectedInvoiceIds((prev) => {
      const next = new Set(prev);
      if (next.has(invoiceId)) {
        next.delete(invoiceId);
      } else {
        next.add(invoiceId);
      }
      return next;
    });
  };

  const handleResolve = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeItem || selectedInvoiceIds.size === 0 || !auditReason.trim()) {
      return;
    }

    setIsResolving(true);
    setError(null);

    try {
      const isShortfall = preview !== null && preview.variance < 0;
      await resolveDispute(activeItem.statement.id, {
        invoiceIds: Array.from(selectedInvoiceIds),
        auditReason: auditReason.trim(),
        shortfallAccountCode: isShortfall ? shortfallAccountCode : undefined,
      });
      onNotify('success', `Resolved dispute ${activeItem.statement.externalReference} and posted journal.`);
      setSelectedInvoiceIds(new Set());
      setShortfallAccountCode('5200');
      setAuditReason('');
      onResolved();
    } catch (err) {
      setError(err);
    } finally {
      setIsResolving(false);
    }
  };

  if (loading && queue.length === 0) {
    return <SkeletonTable rows={6} />;
  }

  if (queue.length === 0 && !error) {
    return (
      <div className="rounded-md border border-zinc-200 bg-white p-8 text-center">
        <StatusIndicator label="All statement lines reconciled. Zero open disputes." tone="emerald" />
      </div>
    );
  }

  return (
    <div className="space-y-4">
      <ErrorBanner error={error as Error | null} onDismiss={() => setError(null)} />

      <div className="grid grid-cols-1 lg:grid-cols-12 border border-zinc-200 rounded-md bg-white overflow-hidden min-h-[540px]">
        {/* Left Pane: Disputed Statements List */}
        <div className="lg:col-span-5 border-b lg:border-b-0 lg:border-r border-zinc-200 divide-y divide-zinc-100 max-h-[680px] overflow-y-auto">
          <div className="bg-zinc-50/80 px-4 py-2.5 border-b border-zinc-200 text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
            Disputed Statements ({queue.length})
          </div>

          {queue.map((item) => {
            const isSelected = activeItem?.statement.id === item.statement.id;
            return (
              <button
                key={item.statement.id}
                type="button"
                onClick={() => {
                  setSelectedStatementId(item.statement.id);
                  setSelectedInvoiceIds(new Set());
                  setShortfallAccountCode('5200');
                  setAuditReason('');
                }}
                className={`w-full text-left px-4 py-3 transition-colors border-l-2 ${
                  isSelected
                    ? 'bg-zinc-50 border-l-zinc-950'
                    : 'border-l-transparent hover:bg-zinc-50/70'
                }`}
              >
                <div className="flex items-center justify-between gap-2 text-[11px] font-mono text-zinc-500">
                  <span>
                    {formatChannelLabel(item.statement.channel)} ·{' '}
                    {formatDateOnly(item.statement.valueDate)}
                  </span>
                  <span className="text-zinc-400">
                    {item.candidateInvoices.length} candidate(s)
                  </span>
                </div>
                <div className="mt-1 flex items-baseline justify-between gap-2">
                  <span className="font-mono text-[13px] font-medium text-zinc-950 truncate">
                    {item.statement.externalReference}
                  </span>
                  <MoneyCell
                    amount={item.statement.amount}
                    currency={item.statement.currency}
                    mutedZero={false}
                    className="text-[13px] font-semibold"
                  />
                </div>
                {item.statement.disputeReason && (
                  <p className="mt-1 text-xs text-rose-700 truncate">
                    {item.statement.disputeReason}
                  </p>
                )}
              </button>
            );
          })}
        </div>

        {/* Right Pane: Resolution Inspector */}
        <div className="lg:col-span-7 p-4 lg:p-5 flex flex-col justify-between gap-4">
          {activeItem && (
            <>
              <div className="space-y-4">
                <div className="border-b border-zinc-200 pb-3 flex flex-wrap items-start justify-between gap-3">
                  <div className="space-y-1">
                    <div className="flex items-center gap-2">
                      <span className="font-mono text-sm font-semibold text-zinc-950">
                        {activeItem.statement.externalReference}
                      </span>
                      <StatusIndicator label={activeItem.statement.matchStatus} />
                    </div>
                    <div className="font-mono text-xs text-zinc-500" title={activeItem.statement.valueDate}>
                      {formatChannelLabel(activeItem.statement.channel)} ·{' '}
                      {activeItem.statement.direction} · Value Date{' '}
                      {formatDateOnly(activeItem.statement.valueDate)}
                    </div>
                    <div>
                      <CopyableMono value={activeItem.statement.fingerprint} truncate />
                    </div>
                    {activeItem.statement.disputeReason && (
                      <p className="text-xs text-rose-700 pt-0.5">
                        Reason: {activeItem.statement.disputeReason}
                      </p>
                    )}
                  </div>

                  <div className="text-right">
                    <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
                      Statement Amount
                    </div>
                    <div className="font-mono text-lg font-semibold tabular-nums text-zinc-950">
                      {formatCurrency(activeItem.statement.amount, activeItem.statement.currency)}
                    </div>
                  </div>
                </div>

                {/* Candidate Open Invoices */}
                <div className="space-y-2">
                  <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
                    Candidate Open Invoices (Select 1 or Many)
                  </div>
                  <div className="border border-zinc-200 rounded overflow-x-auto">
                    <table className="w-full text-left border-collapse">
                      <thead>
                        <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                          <th className="py-2 px-3 w-8">Pick</th>
                          <th className="py-2 px-3">Invoice #</th>
                          <th className="py-2 px-3">Issued</th>
                          <th className="py-2 px-3 text-right">Remaining</th>
                          <th className="py-2 px-3 text-right">Variance</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-zinc-100 text-[13px]">
                        {activeItem.candidateInvoices.length === 0 ? (
                          <tr>
                            <td colSpan={5} className="py-4 px-3 text-center text-xs text-zinc-500">
                              No matching open invoices found within channel/date window.
                            </td>
                          </tr>
                        ) : (
                          activeItem.candidateInvoices.map((cand) => {
                            const checked = selectedInvoiceIds.has(cand.invoiceId);
                            return (
                              <tr
                                key={cand.invoiceId}
                                onClick={() => toggleInvoice(cand.invoiceId)}
                                className={`cursor-pointer hover:bg-zinc-50/80 ${
                                  checked ? 'bg-zinc-50' : ''
                                }`}
                              >
                                <td className="py-2 px-3">
                                  <input
                                    type="checkbox"
                                    checked={checked}
                                    onChange={() => toggleInvoice(cand.invoiceId)}
                                    onClick={(e) => e.stopPropagation()}
                                    aria-label={`Select invoice ${cand.invoiceNumber}`}
                                    className="rounded border-zinc-300 text-zinc-950 focus:ring-zinc-950"
                                  />
                                </td>
                                <td className="py-2 px-3 font-mono text-xs font-medium text-zinc-950">
                                  {cand.invoiceNumber}
                                </td>
                                <td
                                  className="py-2 px-3 text-xs text-zinc-500 whitespace-nowrap"
                                  title={cand.issuedAtUtc}
                                >
                                  {formatLocalTimestamp(cand.issuedAtUtc)}
                                </td>
                                <td className="py-2 px-3 text-right">
                                  <MoneyCell
                                    amount={cand.remainingAmount}
                                    currency={cand.currency}
                                    mutedZero={false}
                                  />
                                </td>
                                <td className="py-2 px-3 text-right">
                                  <MoneyCell
                                    amount={cand.amountVariance}
                                    currency={cand.currency}
                                    showSign
                                  />
                                </td>
                              </tr>
                            );
                          })
                        )}
                      </tbody>
                    </table>
                  </div>
                </div>

                {/* Shortfall Account Selector (rendered when variance < 0) */}
                {preview && preview.variance < 0 && (
                  <div className="rounded border border-zinc-200 bg-white p-3 space-y-2">
                    <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
                      Shortfall Account (Debit Allocation)
                    </div>
                    <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                      <label
                        className={`flex items-center gap-2 rounded border px-3 py-2 text-xs cursor-pointer transition-colors ${
                          shortfallAccountCode === '5200'
                            ? 'border-zinc-950 bg-zinc-50 font-medium text-zinc-950'
                            : 'border-zinc-200 bg-white text-zinc-700 hover:bg-zinc-50'
                        }`}
                      >
                        <input
                          type="radio"
                          name="shortfallAccountCode"
                          value="5200"
                          checked={shortfallAccountCode === '5200'}
                          onChange={() => setShortfallAccountCode('5200')}
                          className="text-zinc-950 focus:ring-zinc-950"
                        />
                        <span className="font-mono">5200 · Uncollectible Write-Off Expense</span>
                      </label>

                      <label
                        className={`flex items-center gap-2 rounded border px-3 py-2 text-xs cursor-pointer transition-colors ${
                          shortfallAccountCode === '5100'
                            ? 'border-zinc-950 bg-zinc-50 font-medium text-zinc-950'
                            : 'border-zinc-200 bg-white text-zinc-700 hover:bg-zinc-50'
                        }`}
                      >
                        <input
                          type="radio"
                          name="shortfallAccountCode"
                          value="5100"
                          checked={shortfallAccountCode === '5100'}
                          onChange={() => setShortfallAccountCode('5100')}
                          className="text-zinc-950 focus:ring-zinc-950"
                        />
                        <span className="font-mono">5100 · Payment Gateway MDR Expense</span>
                      </label>
                    </div>
                  </div>
                )}

                {/* Accounting Impact & Live Double-Entry Preview */}
                {preview && (
                  <div className="bg-zinc-50 border border-zinc-200 rounded p-3 space-y-2.5">
                    <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
                      <span className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
                        Accounting Impact Preview
                      </span>
                      <span className="font-mono tabular-nums text-zinc-700">
                        {formatCurrency(activeItem.statement.amount, activeItem.statement.currency)} −{' '}
                        {formatCurrency(selectedExpectedGross, activeItem.statement.currency)} ={' '}
                        <span
                          className={
                            preview.variance > 0
                              ? 'text-emerald-700 font-semibold'
                              : preview.variance < 0
                                ? 'text-amber-700 font-semibold'
                                : 'text-zinc-950 font-semibold'
                          }
                        >
                          {formatCurrency(preview.variance, activeItem.statement.currency, {
                            showSign: true,
                          })}
                        </span>
                      </span>
                    </div>

                    <table className="w-full text-left border-collapse bg-white border border-zinc-200 rounded">
                      <thead>
                        <tr className="border-b border-zinc-200 bg-zinc-50 text-[10px] font-semibold uppercase tracking-wider text-zinc-500">
                          <th className="py-1.5 px-2.5">Account</th>
                          <th className="py-1.5 px-2.5 text-right">Debit</th>
                          <th className="py-1.5 px-2.5 text-right">Credit</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-zinc-100 text-xs">
                        {preview.lines.map((line, i) => (
                          <tr key={i}>
                            <td className="py-1.5 px-2.5 font-mono text-zinc-800">
                              {line.accountName}
                            </td>
                            <td className="py-1.5 px-2.5 text-right">
                              {line.side === 'Debit' ? (
                                <MoneyCell
                                  amount={line.amount}
                                  currency={activeItem.statement.currency}
                                  mutedZero={false}
                                />
                              ) : (
                                <span className="font-mono text-zinc-300">—</span>
                              )}
                            </td>
                            <td className="py-1.5 px-2.5 text-right">
                              {line.side === 'Credit' ? (
                                <MoneyCell
                                  amount={line.amount}
                                  currency={activeItem.statement.currency}
                                  mutedZero={false}
                                />
                              ) : (
                                <span className="font-mono text-zinc-300">—</span>
                              )}
                            </td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </div>

              {/* Resolution Form */}
              <form onSubmit={handleResolve} className="border-t border-zinc-200 pt-3 space-y-3">
                <div className="space-y-1">
                  <label
                    htmlFor="dispute-audit-reason"
                    className="block text-[11px] font-semibold uppercase tracking-wider text-zinc-500"
                  >
                    Audit Reason (Required)
                  </label>
                  <input
                    id="dispute-audit-reason"
                    type="text"
                    value={auditReason}
                    onChange={(e) => setAuditReason(e.target.value)}
                    placeholder="e.g., Confirmed customer transfer with Rp2,000 bank admin deduction"
                    className="w-full rounded border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-950 placeholder:text-zinc-400 focus:border-zinc-950 focus:outline-none"
                  />
                </div>
                <div className="flex justify-end">
                  <button
                    type="submit"
                    disabled={
                      isResolving || selectedInvoiceIds.size === 0 || !auditReason.trim()
                    }
                    className="h-8 rounded bg-zinc-950 px-4 text-xs font-medium text-white hover:bg-zinc-800 disabled:opacity-40 disabled:cursor-not-allowed"
                  >
                    {isResolving ? 'Posting Journal...' : 'Resolve & Post Journal'}
                  </button>
                </div>
              </form>
            </>
          )}
        </div>
      </div>
    </div>
  );
}

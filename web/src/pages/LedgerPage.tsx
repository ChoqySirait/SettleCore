import { Fragment, useEffect, useMemo, useState } from 'react';
import { ChevronDown, ChevronRight } from 'lucide-react';
import { getJournalEntries, getTrialBalance, reverseJournalEntry } from '../api/client';
import type { JournalEntryDto, TrialBalanceDto } from '../api/types';
import { formatUtcTimestamp } from '../utils/formatters';
import { ConfirmAuditModal } from '../components/ui/ConfirmAuditModal';
import { CopyableMono } from '../components/ui/CopyableMono';
import { ErrorBanner } from '../components/ui/ErrorBanner';
import { MoneyCell } from '../components/ui/MoneyCell';
import { StatusIndicator } from '../components/ui/StatusIndicator';

interface LedgerPageProps {
  refreshVersion: number;
  onMutated: () => void;
}

export function LedgerPage({ refreshVersion, onMutated }: LedgerPageProps) {
  const [trialBalance, setTrialBalance] = useState<TrialBalanceDto | null>(null);
  const [entries, setEntries] = useState<JournalEntryDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [totalPages, setTotalPages] = useState(0);
  const [page, setPage] = useState(1);
  const pageSize = 15;

  const [searchTerm, setSearchTerm] = useState('');
  const [onlyReversals, setOnlyReversals] = useState(false);
  const [expandedIds, setExpandedIds] = useState<Set<string>>(new Set());
  const [reverseTarget, setReverseTarget] = useState<JournalEntryDto | null>(null);
  const [isReversing, setIsReversing] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    setPage(1);
  }, [searchTerm, onlyReversals]);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);

    Promise.all([
      getTrialBalance(),
      getJournalEntries({
        search: searchTerm.trim() || undefined,
        onlyReversals: onlyReversals ? true : undefined,
        page,
        pageSize,
      }),
    ])
      .then(([tb, pagedEntries]) => {
        if (!active) return;
        setTrialBalance(tb);
        setEntries(pagedEntries.items);
        setTotalCount(pagedEntries.totalCount);
        setTotalPages(pagedEntries.totalPages);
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
  }, [searchTerm, onlyReversals, page, refreshVersion]);

  const accountLookup = useMemo(() => {
    const map: Record<string, string> = {};
    if (trialBalance) {
      for (const acc of trialBalance.accounts) {
        map[acc.id] = `${acc.code} · ${acc.name}`;
      }
    }
    return map;
  }, [trialBalance]);

  const toggleExpand = (id: string) => {
    setExpandedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) {
        next.delete(id);
      } else {
        next.add(id);
      }
      return next;
    });
  };

  const handleConfirmReverse = async (reason: string) => {
    if (!reverseTarget) return;
    setIsReversing(true);
    setError(null);

    try {
      await reverseJournalEntry(reverseTarget.id, { reason });
      setReverseTarget(null);
      onMutated();
    } catch (err) {
      setError(err);
    } finally {
      setIsReversing(false);
    }
  };

  const startItem = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
  const endItem = Math.min(page * pageSize, totalCount);

  return (
    <div className="space-y-5">
      <ErrorBanner error={error as Error | null} onDismiss={() => setError(null)} />

      {/* Top Panel: Real-Time Trial Balance Statement */}
      <section className="rounded-md border border-zinc-200 bg-white overflow-hidden">
        <div className="border-b border-zinc-200 px-4 py-3 flex flex-wrap items-center justify-between gap-2">
          <div>
            <h2 className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              Trial Balance Statement
            </h2>
            {trialBalance && (
              <p className="font-mono text-xs text-zinc-500 mt-0.5">
                As of {formatUtcTimestamp(trialBalance.asOfUtc)}
              </p>
            )}
          </div>
          {trialBalance && (
            <StatusIndicator
              label={trialBalance.isBalanced ? 'Balanced' : 'Unbalanced'}
              tone={trialBalance.isBalanced ? 'emerald' : 'rose'}
            />
          )}
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <thead>
              <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                <th className="py-2.5 px-3">Code</th>
                <th className="py-2.5 px-3">Account</th>
                <th className="py-2.5 px-3">Type</th>
                <th className="py-2.5 px-3">Normal</th>
                <th className="py-2.5 px-3 text-right">Total Debits</th>
                <th className="py-2.5 px-3 text-right">Total Credits</th>
                <th className="py-2.5 px-3 text-right">Net Balance</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-zinc-100 text-[13px]">
              {!trialBalance ? (
                <tr>
                  <td colSpan={7} className="py-6 px-3 text-center text-xs text-zinc-500 font-mono">
                    Loading trial balance...
                  </td>
                </tr>
              ) : (
                trialBalance.accounts.map((acc) => (
                  <tr key={acc.id} className="hover:bg-zinc-50/80">
                    <td className="py-2.5 px-3 font-mono text-xs font-medium text-zinc-950">
                      {acc.code}
                    </td>
                    <td className="py-2.5 px-3 text-zinc-900">{acc.name}</td>
                    <td className="py-2.5 px-3 font-mono text-xs text-zinc-600">{acc.type}</td>
                    <td className="py-2.5 px-3 font-mono text-xs text-zinc-600">
                      {acc.normalBalance}
                    </td>
                    <td className="py-2.5 px-3 text-right">
                      <MoneyCell amount={acc.totalDebits} currency={acc.currency} />
                    </td>
                    <td className="py-2.5 px-3 text-right">
                      <MoneyCell amount={acc.totalCredits} currency={acc.currency} />
                    </td>
                    <td className="py-2.5 px-3 text-right font-medium">
                      <MoneyCell amount={acc.netBalance} currency={acc.currency} />
                    </td>
                  </tr>
                ))
              )}
            </tbody>
            {trialBalance && (
              <tfoot>
                <tr className="border-t border-zinc-900 bg-zinc-50/50 text-[13px] font-semibold">
                  <td colSpan={4} className="py-2.5 px-3 text-xs uppercase tracking-wider text-zinc-700">
                    Grand Totals
                  </td>
                  <td className="py-2.5 px-3 text-right border-b-4 border-double border-zinc-900">
                    <MoneyCell
                      amount={trialBalance.grandTotalDebits}
                      currency={trialBalance.currency}
                      mutedZero={false}
                    />
                  </td>
                  <td className="py-2.5 px-3 text-right border-b-4 border-double border-zinc-900">
                    <MoneyCell
                      amount={trialBalance.grandTotalCredits}
                      currency={trialBalance.currency}
                      mutedZero={false}
                    />
                  </td>
                  <td className="py-2.5 px-3 text-right font-mono text-xs text-zinc-500">
                    {trialBalance.isBalanced ? 'Δ 0' : 'OUT OF BALANCE'}
                  </td>
                </tr>
              </tfoot>
            )}
          </table>
        </div>
      </section>

      {/* Bottom Panel: Append-Only Journal Audit Log */}
      <section className="rounded-md border border-zinc-200 bg-white overflow-hidden">
        <div className="border-b border-zinc-200 px-4 py-3 flex flex-wrap items-center justify-between gap-3">
          <div>
            <h2 className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              Append-Only Journal Audit Log
            </h2>
            <p className="text-xs text-zinc-500 mt-0.5">
              Ledger is strictly append-only. Corrections require compensating reversal entries.
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-3">
            <label className="inline-flex items-center gap-1.5 text-xs text-zinc-700 cursor-pointer">
              <input
                type="checkbox"
                checked={onlyReversals}
                onChange={(e) => setOnlyReversals(e.target.checked)}
                className="rounded border-zinc-300 text-zinc-950 focus:ring-zinc-950"
              />
              <span>Reversals only</span>
            </label>
            <input
              type="search"
              value={searchTerm}
              onChange={(e) => setSearchTerm(e.target.value)}
              placeholder="Search reference code..."
              className="h-7 w-48 rounded border border-zinc-300 bg-white px-2.5 text-xs text-zinc-900 placeholder:text-zinc-400 focus:border-zinc-950 focus:outline-none"
            />
          </div>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <thead>
              <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                <th className="py-2.5 px-3 w-8"></th>
                <th className="py-2.5 px-3">Reference</th>
                <th className="py-2.5 px-3">Posted (UTC)</th>
                <th className="py-2.5 px-3">Description</th>
                <th className="py-2.5 px-3">Type</th>
                <th className="py-2.5 px-3 text-right">Total Amount</th>
                <th className="py-2.5 px-3 text-right">Action</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-zinc-100 text-[13px]">
              {loading && entries.length === 0 ? (
                <tr>
                  <td colSpan={7} className="py-6 px-3 text-center text-xs text-zinc-500 font-mono">
                    Loading journal entries...
                  </td>
                </tr>
              ) : entries.length === 0 ? (
                <tr>
                  <td colSpan={7} className="py-6 px-3 text-center text-xs text-zinc-500">
                    No posted journal entries found.
                  </td>
                </tr>
              ) : (
                entries.map((entry) => {
                  const isExpanded = expandedIds.has(entry.id);
                  return (
                    <Fragment key={entry.id}>
                      <tr className="hover:bg-zinc-50/80">
                        <td className="py-2.5 px-3">
                          <button
                            type="button"
                            onClick={() => toggleExpand(entry.id)}
                            aria-label={`Toggle lines for ${entry.referenceCode}`}
                            className="text-zinc-500 hover:text-zinc-950 p-0.5 rounded"
                          >
                            {isExpanded ? (
                              <ChevronDown className="h-4 w-4" strokeWidth={1.5} />
                            ) : (
                              <ChevronRight className="h-4 w-4" strokeWidth={1.5} />
                            )}
                          </button>
                        </td>
                        <td className="py-2.5 px-3 whitespace-nowrap">
                          <CopyableMono value={entry.referenceCode} />
                        </td>
                        <td className="py-2.5 px-3 font-mono text-xs text-zinc-600 whitespace-nowrap">
                          {formatUtcTimestamp(entry.postedAtUtc)}
                        </td>
                        <td className="py-2.5 px-3 text-zinc-800 max-w-md truncate">
                          {entry.description}
                        </td>
                        <td className="py-2.5 px-3 whitespace-nowrap">
                          <StatusIndicator
                            label={entry.isReversal ? 'Reversal' : 'Original'}
                            tone={entry.isReversal ? 'rose' : 'zinc'}
                          />
                        </td>
                        <td className="py-2.5 px-3 text-right">
                          <MoneyCell
                            amount={entry.totalDebits}
                            currency={entry.currency}
                            mutedZero={false}
                          />
                        </td>
                        <td className="py-2.5 px-3 text-right whitespace-nowrap">
                          <button
                            type="button"
                            disabled={entry.isReversal}
                            title={
                              entry.isReversal
                                ? 'Reversal entries cannot be reversed'
                                : 'Post compensating reversal entry'
                            }
                            onClick={() => setReverseTarget(entry)}
                            className={`text-xs font-medium ${
                              entry.isReversal
                                ? 'text-zinc-400 opacity-40 cursor-not-allowed'
                                : 'text-rose-700 hover:text-rose-900 hover:underline underline-offset-2'
                            }`}
                          >
                            Reverse
                          </button>
                        </td>
                      </tr>

                      {isExpanded && (
                        <tr className="bg-zinc-50/70">
                          <td colSpan={7} className="px-8 py-3">
                            <div className="rounded border border-zinc-200 bg-white overflow-hidden">
                              <table className="w-full text-left border-collapse">
                                <thead>
                                  <tr className="border-b border-zinc-200 bg-zinc-50 text-[10px] font-semibold uppercase tracking-wider text-zinc-500">
                                    <th className="py-1.5 px-3">Account</th>
                                    <th className="py-1.5 px-3">Memo</th>
                                    <th className="py-1.5 px-3 text-right">Debit</th>
                                    <th className="py-1.5 px-3 text-right">Credit</th>
                                  </tr>
                                </thead>
                                <tbody className="divide-y divide-zinc-100 text-xs">
                                  {entry.lines.map((line, i) => (
                                    <tr key={i}>
                                      <td className="py-1.5 px-3 font-mono text-zinc-800">
                                        {accountLookup[line.accountId] ?? line.accountId}
                                      </td>
                                      <td className="py-1.5 px-3 text-zinc-600">
                                        {line.memo ?? '—'}
                                      </td>
                                      <td className="py-1.5 px-3 text-right">
                                        {line.side === 'Debit' ? (
                                          <MoneyCell
                                            amount={line.amount}
                                            currency={line.currency}
                                            mutedZero={false}
                                          />
                                        ) : (
                                          <span className="font-mono text-zinc-300">—</span>
                                        )}
                                      </td>
                                      <td className="py-1.5 px-3 text-right">
                                        {line.side === 'Credit' ? (
                                          <MoneyCell
                                            amount={line.amount}
                                            currency={line.currency}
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
                          </td>
                        </tr>
                      )}
                    </Fragment>
                  );
                })
              )}
            </tbody>
          </table>
        </div>

        <div className="border-t border-zinc-200 px-4 py-2.5 flex items-center justify-between text-xs text-zinc-600">
          <span className="font-mono tabular-nums">
            Showing {startItem}–{endItem} of {totalCount}
          </span>
          <div className="flex items-center gap-2">
            <button
              type="button"
              disabled={page <= 1}
              onClick={() => setPage((p) => Math.max(1, p - 1))}
              className="h-7 rounded border border-zinc-300 bg-white px-2.5 text-xs font-medium text-zinc-800 hover:bg-zinc-50 disabled:opacity-40 disabled:cursor-not-allowed"
            >
              Previous
            </button>
            <button
              type="button"
              disabled={page >= totalPages}
              onClick={() => setPage((p) => p + 1)}
              className="h-7 rounded border border-zinc-300 bg-white px-2.5 text-xs font-medium text-zinc-800 hover:bg-zinc-50 disabled:opacity-40 disabled:cursor-not-allowed"
            >
              Next
            </button>
          </div>
        </div>
      </section>

      <ConfirmAuditModal
        isOpen={reverseTarget !== null}
        title="Post Compensating Reversal Entry"
        targetLabel={
          reverseTarget
            ? `${reverseTarget.referenceCode} · ${reverseTarget.currency} ${reverseTarget.totalDebits.toLocaleString('en-US')}`
            : ''
        }
        description="Posted journal entries cannot be edited or deleted. Confirming posts a new linked reversal entry swapping all debits and credits."
        confirmButtonLabel="Post Reversal Entry"
        isSubmitting={isReversing}
        onConfirm={handleConfirmReverse}
        onClose={() => setReverseTarget(null)}
      />
    </div>
  );
}

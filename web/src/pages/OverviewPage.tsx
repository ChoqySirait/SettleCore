import { useEffect, useState } from 'react';
import { ArrowRight, X } from 'lucide-react';
import {
  getJournalEntries,
  getMatches,
  getReconciliationSummary,
  getStatements,
} from '../api/client';
import type {
  MatchStrategy,
  ReconciliationDashboardSummaryDto,
  ReconciliationMatchDto,
} from '../api/types';
import {
  STRATEGY_META,
  STRATEGY_ORDER,
  formatCurrency,
  formatPercentage,
  formatStrategyLabel,
} from '../lib/format';
import { CopyableMono } from '../components/ui/CopyableMono';
import { ErrorBanner } from '../components/ui/ErrorBanner';
import { MoneyCell } from '../components/ui/MoneyCell';
import { SkeletonMetricStrip, SkeletonTable } from '../components/ui/SkeletonBlock';
import { StrategyBadge } from '../components/ui/StrategyBadge';
import type { WorkspaceTab } from '../components/layout/OpsLayout';

interface OverviewPageProps {
  refreshVersion: number;
  onNavigate: (tab: WorkspaceTab) => void;
  onInspectJournal: (journalId: string) => void;
  onSeedDemo: () => Promise<void>;
  isSeeding: boolean;
}

export function OverviewPage({
  refreshVersion,
  onNavigate,
  onInspectJournal,
  onSeedDemo,
  isSeeding,
}: OverviewPageProps) {
  const [summary, setSummary] = useState<ReconciliationDashboardSummaryDto | null>(null);
  const [allMatches, setAllMatches] = useState<ReconciliationMatchDto[]>([]);
  const [statementRefs, setStatementRefs] = useState<Record<string, string>>({});
  const [journalRefs, setJournalRefs] = useState<Record<string, string>>({});
  const [selectedStrategy, setSelectedStrategy] = useState<MatchStrategy | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);

    Promise.all([
      getReconciliationSummary(),
      getMatches({ page: 1, pageSize: 100 }),
      getStatements({ page: 1, pageSize: 100 }),
      getJournalEntries({ page: 1, pageSize: 100 }),
    ])
      .then(([summaryRes, allMatchesRes, stmtsRes, journalsRes]) => {
        if (!active) return;
        setSummary(summaryRes);
        setAllMatches(allMatchesRes.items);

        const stmtMap: Record<string, string> = {};
        for (const s of stmtsRes.items) {
          stmtMap[s.id] = s.externalReference;
        }
        setStatementRefs(stmtMap);

        const jrnMap: Record<string, string> = {};
        for (const j of journalsRes.items) {
          jrnMap[j.id] = j.referenceCode;
        }
        setJournalRefs(jrnMap);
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
  }, [refreshVersion]);

  if (loading && !summary) {
    return (
      <div className="space-y-5">
        <SkeletonMetricStrip />
        <SkeletonTable rows={6} />
      </div>
    );
  }

  if (error) {
    return <ErrorBanner error={error as Error} />;
  }

  if (summary && summary.totalInvoices === 0 && summary.totalStatements === 0) {
    return (
      <div className="min-h-[calc(100vh-140px)] flex items-center justify-center">
        <div className="w-full max-w-md rounded-md border border-zinc-200 bg-white p-6 space-y-4 text-center">
          <div className="space-y-1.5">
            <h2 className="text-sm font-semibold text-zinc-950">Workspace Ready</h2>
            <p className="text-xs text-zinc-600 leading-relaxed">
              No transactions imported yet. Upload a bank/QRIS statement or load sample data to begin.
            </p>
          </div>

          <div className="flex flex-wrap items-center justify-center gap-2.5 pt-1">
            <button
              type="button"
              onClick={() => onNavigate('ingestion')}
              className="h-8 rounded bg-zinc-950 px-3.5 text-xs font-medium text-white hover:bg-zinc-800"
            >
              Open CSV/JSON Ingestion
            </button>
            <button
              type="button"
              onClick={onSeedDemo}
              disabled={isSeeding}
              className="h-8 rounded border border-zinc-300 bg-white px-3.5 text-xs font-medium text-zinc-800 hover:bg-zinc-50 disabled:opacity-50"
            >
              {isSeeding ? 'Loading...' : 'Load Sample Data'}
            </button>
          </div>
        </div>
      </div>
    );
  }

  if (!summary) {
    return null;
  }

  const matchedInvoices =
    (summary.invoicesByStatus.Matched ?? 0) + (summary.invoicesByStatus.MatchedWithVariance ?? 0);
  const totalMatches = allMatches.length;

  const strategyCounts = STRATEGY_ORDER.map((key) => {
    const meta = STRATEGY_META[key];
    const count = allMatches.filter((m) => m.strategy === key).length;
    const pct = totalMatches > 0 ? (count * 100) / totalMatches : 0;
    return { ...meta, count, pct };
  });

  const filteredMatches = (
    selectedStrategy ? allMatches.filter((m) => m.strategy === selectedStrategy) : allMatches
  ).slice(0, 15);

  const toggleStrategyFilter = (strategy: MatchStrategy) => {
    setSelectedStrategy((current) => (current === strategy ? null : strategy));
  };

  return (
    <div className="space-y-5">
      {/* Unified Horizontal Metric Strip */}
      <section aria-label="Operational KPIs">
        <div className="grid grid-cols-2 lg:grid-cols-4 divide-y lg:divide-y-0 lg:divide-x divide-zinc-200 border border-zinc-200 rounded-md bg-white">
          <div className="p-4 space-y-1">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              AUTO-MATCH RATE
            </div>
            <div className="font-mono text-xl font-semibold tabular-nums text-zinc-950">
              {formatPercentage(summary.autoMatchRatePercentage)}
            </div>
            <div className="font-mono text-xs text-zinc-500 tabular-nums">
              {matchedInvoices} / {summary.totalInvoices} invoices settled
            </div>
          </div>

          <div className="p-4 space-y-1">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              SETTLED CASH ({summary.currency})
            </div>
            <div className="font-mono text-xl font-semibold tabular-nums text-zinc-950">
              {formatCurrency(summary.totalSettledCash, summary.currency)}
            </div>
            <div className="font-mono text-xs text-zinc-500 tabular-nums">
              Gross {formatCurrency(summary.totalInvoiceGrossAmount, summary.currency)}
            </div>
          </div>

          <div className="p-4 space-y-1">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              OPEN DISPUTES
            </div>
            <div
              className={`font-mono text-xl font-semibold tabular-nums ${
                summary.openDisputeCount > 0 ? 'text-rose-700' : 'text-zinc-950'
              }`}
            >
              {summary.openDisputeCount}
            </div>
            <div>
              <button
                type="button"
                onClick={() => onNavigate('disputes')}
                className="inline-flex items-center gap-1 text-xs font-medium text-zinc-600 hover:text-zinc-950"
              >
                <span>Inspect queue</span>
                <ArrowRight className="h-3 w-3" strokeWidth={1.5} />
              </button>
            </div>
          </div>

          <div className="p-4 space-y-1">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              NET FEE &amp; VARIANCE
            </div>
            <div className="flex items-baseline justify-between gap-2 text-xs">
              <span className="text-zinc-500">MDR Exp</span>
              <span className="font-mono font-medium tabular-nums text-amber-700">
                -{formatCurrency(summary.totalMdrExpense, summary.currency)}
              </span>
            </div>
            <div className="flex items-baseline justify-between gap-2 text-xs">
              <span className="text-zinc-500">Var Inc</span>
              <span className="font-mono font-medium tabular-nums text-emerald-700">
                +{formatCurrency(summary.totalVarianceIncome, summary.currency)}
              </span>
            </div>
          </div>
        </div>
      </section>

      {/* Interactive Match Strategy Distribution */}
      <section className="rounded-md border border-zinc-200 bg-white p-4 space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
            Match Strategy Distribution
          </h2>
          <span className="font-mono text-xs text-zinc-500 tabular-nums">
            {totalMatches} total matches · click segment to filter
          </span>
        </div>

        <div className="h-2 w-full overflow-hidden rounded bg-zinc-100 flex">
          {strategyCounts.map((s) =>
            s.count > 0 ? (
              <button
                key={s.key}
                type="button"
                onClick={() => toggleStrategyFilter(s.key)}
                style={{ width: `${s.pct}%` }}
                className={`${s.barClass} transition-opacity ${
                  selectedStrategy && selectedStrategy !== s.key
                    ? 'opacity-30'
                    : 'hover:opacity-85'
                }`}
                title={`${s.label}: ${s.count} (${s.pct.toFixed(1)}%)`}
                aria-label={`Filter by ${s.label}`}
              />
            ) : null,
          )}
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-x-4 gap-y-1 pt-1">
          {strategyCounts.map((s) => {
            const isSelected = selectedStrategy === s.key;
            return (
              <button
                key={s.key}
                type="button"
                onClick={() => toggleStrategyFilter(s.key)}
                className={`flex items-center justify-between rounded px-2 py-1.5 text-xs transition-colors border ${
                  isSelected
                    ? 'border-zinc-950 bg-zinc-50 font-medium'
                    : 'border-transparent border-b-zinc-100 hover:bg-zinc-50'
                }`}
              >
                <span className="flex items-center gap-2 text-zinc-800">
                  <span className={`h-2 w-2 rounded-full ${s.dotClass}`} />
                  <span>{s.label}</span>
                </span>
                <span className="font-mono tabular-nums text-zinc-950">
                  {s.count}{' '}
                  <span className="text-zinc-400">({s.pct.toFixed(0)}%)</span>
                </span>
              </button>
            );
          })}
        </div>
      </section>

      {/* Recent Reconciliation Matches Table */}
      <section className="rounded-md border border-zinc-200 bg-white overflow-hidden">
        <div className="border-b border-zinc-200 px-4 py-3 flex flex-wrap items-center justify-between gap-2">
          <div className="flex items-center gap-2.5">
            <h2 className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              Recent Reconciliation Matches
            </h2>
            {selectedStrategy && (
              <button
                type="button"
                onClick={() => setSelectedStrategy(null)}
                className="inline-flex items-center gap-1 rounded border border-zinc-300 bg-zinc-50 px-2 py-0.5 text-[11px] font-medium text-zinc-800 hover:bg-zinc-100"
              >
                <span>Filtered by: {formatStrategyLabel(selectedStrategy)}</span>
                <X className="h-3 w-3 text-zinc-500" strokeWidth={1.5} />
              </button>
            )}
          </div>
          <span className="font-mono text-xs text-zinc-500">
            Showing {filteredMatches.length} record(s)
          </span>
        </div>

        <div className="overflow-x-auto">
          <table className="w-full text-left border-collapse">
            <thead>
              <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                <th className="py-2.5 px-3">Statement Ref</th>
                <th className="py-2.5 px-3">Strategy</th>
                <th className="py-2.5 px-3">Invoices</th>
                <th className="py-2.5 px-3 text-right">Expected Gross</th>
                <th className="py-2.5 px-3 text-right">Actual Settled</th>
                <th className="py-2.5 px-3 text-right">Variance</th>
                <th className="py-2.5 px-3">Journal Ref</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-zinc-100 text-[13px]">
              {filteredMatches.length === 0 ? (
                <tr>
                  <td colSpan={7} className="py-6 px-3 text-center text-xs text-zinc-500">
                    {selectedStrategy
                      ? `No matches found for strategy "${formatStrategyLabel(selectedStrategy)}".`
                      : 'No reconciliation matches recorded yet. Click Run Reconciliation above to match ingested lines.'}
                  </td>
                </tr>
              ) : (
                filteredMatches.map((match) => {
                  const stmtRef = statementRefs[match.statementLineId] ?? match.statementLineId.slice(0, 8);
                  const jrnRef = match.journalEntryId
                    ? journalRefs[match.journalEntryId] ?? `STL-${match.id.slice(0, 8).toUpperCase()}`
                    : null;

                  return (
                    <tr key={match.id} className="hover:bg-zinc-50/80">
                      <td className="py-2.5 px-3 font-mono text-xs text-zinc-900 whitespace-nowrap">
                        {stmtRef}
                      </td>
                      <td className="py-2.5 px-3 whitespace-nowrap">
                        <StrategyBadge strategy={match.strategy} />
                      </td>
                      <td className="py-2.5 px-3 font-mono text-xs text-zinc-700 whitespace-nowrap">
                        {match.invoiceIds.length > 1
                          ? `${match.invoiceIds.length} invoices (Batch)`
                          : '1 invoice'}
                      </td>
                      <td className="py-2.5 px-3 text-right">
                        <MoneyCell amount={match.expectedGrossTotal} currency={match.currency} mutedZero={false} />
                      </td>
                      <td className="py-2.5 px-3 text-right">
                        <MoneyCell amount={match.actualSettledAmount} currency={match.currency} mutedZero={false} />
                      </td>
                      <td className="py-2.5 px-3 text-right">
                        <MoneyCell amount={match.varianceAmount} currency={match.currency} showSign />
                      </td>
                      <td className="py-2.5 px-3 whitespace-nowrap">
                        {jrnRef && match.journalEntryId ? (
                          <span className="inline-flex items-center gap-1.5">
                            <button
                              type="button"
                              onClick={() => onInspectJournal(match.journalEntryId!)}
                              title="Inspect journal entry in Ledger & Trial Balance"
                              className="font-mono text-xs font-medium text-zinc-900 underline decoration-zinc-300 underline-offset-2 hover:decoration-zinc-950"
                            >
                              {jrnRef}
                            </button>
                            <CopyableMono value={jrnRef} className="text-zinc-400" />
                          </span>
                        ) : (
                          <span className="font-mono text-xs text-zinc-400">—</span>
                        )}
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}

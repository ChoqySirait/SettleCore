import { useEffect, useState } from 'react';
import { ArrowRight } from 'lucide-react';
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
import { formatCurrency, formatPercentage } from '../utils/formatters';
import { CopyableMono } from '../components/ui/CopyableMono';
import { ErrorBanner } from '../components/ui/ErrorBanner';
import { MoneyCell } from '../components/ui/MoneyCell';
import type { WorkspaceTab } from '../components/layout/OpsLayout';

interface OverviewPageProps {
  refreshVersion: number;
  onNavigate: (tab: WorkspaceTab) => void;
  onSeedDemo: () => Promise<void>;
  isSeeding: boolean;
}

const STRATEGIES: { key: MatchStrategy; label: string; barClass: string }[] = [
  { key: 'Exact', label: 'Exact', barClass: 'bg-zinc-900' },
  { key: 'MdrTolerance', label: 'MdrTolerance', barClass: 'bg-zinc-600' },
  { key: 'UniqueCodeVariance', label: 'UniqueCodeVariance', barClass: 'bg-zinc-500' },
  { key: 'BatchSettlement', label: 'BatchSettlement', barClass: 'bg-zinc-400' },
  { key: 'PartialSettlement', label: 'PartialSettlement', barClass: 'bg-zinc-300' },
  { key: 'ManualResolution', label: 'ManualResolution', barClass: 'bg-emerald-600' },
];

export function OverviewPage({
  refreshVersion,
  onNavigate,
  onSeedDemo,
  isSeeding,
}: OverviewPageProps) {
  const [summary, setSummary] = useState<ReconciliationDashboardSummaryDto | null>(null);
  const [matches, setMatches] = useState<ReconciliationMatchDto[]>([]);
  const [allMatches, setAllMatches] = useState<ReconciliationMatchDto[]>([]);
  const [statementRefs, setStatementRefs] = useState<Record<string, string>>({});
  const [journalRefs, setJournalRefs] = useState<Record<string, string>>({});
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    let active = true;
    setLoading(true);
    setError(null);

    Promise.all([
      getReconciliationSummary(),
      getMatches({ page: 1, pageSize: 15 }),
      getMatches({ page: 1, pageSize: 100 }),
      getStatements({ page: 1, pageSize: 100 }),
      getJournalEntries({ page: 1, pageSize: 100 }),
    ])
      .then(([summaryRes, recentMatchesRes, allMatchesRes, stmtsRes, journalsRes]) => {
        if (!active) return;
        setSummary(summaryRes);
        setMatches(recentMatchesRes.items);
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
      <div className="rounded-md border border-zinc-200 bg-white p-6 text-xs text-zinc-500 font-mono">
        Loading operational metrics...
      </div>
    );
  }

  if (error) {
    return <ErrorBanner error={error as Error} />;
  }

  if (summary && summary.totalInvoices === 0 && summary.totalStatements === 0) {
    return (
      <div className="rounded-md border border-zinc-200 bg-white p-6 max-w-2xl space-y-4">
        <div className="space-y-1">
          <h2 className="text-sm font-semibold text-zinc-950">Ledger &amp; Reconciliation Workspace Ready</h2>
          <p className="text-xs text-zinc-600 leading-relaxed">
            No internal invoices or external bank statements have been ingested yet. Initialize the workspace using one of the workflows below:
          </p>
        </div>
        <ol className="space-y-2 border-t border-b border-zinc-100 py-3 text-xs text-zinc-700 list-decimal list-inside font-mono">
          <li>Ingest internal sales invoices and external QRIS/Bank/Cash statements (.csv or .json).</li>
          <li>Execute deterministic 5-stage matching and verify automated double-entry journal postings.</li>
          <li>Triage disputed inflows and inspect the real-time Trial Balance.</li>
        </ol>
        <div className="flex flex-wrap items-center gap-2.5">
          <button
            type="button"
            onClick={onSeedDemo}
            disabled={isSeeding}
            className="h-8 rounded bg-zinc-950 px-3.5 text-xs font-medium text-white hover:bg-zinc-800 disabled:opacity-50"
          >
            {isSeeding ? 'Seeding...' : 'Seed Realistic SME Dataset'}
          </button>
          <button
            type="button"
            onClick={() => onNavigate('ingestion')}
            className="h-8 rounded border border-zinc-300 bg-white px-3.5 text-xs font-medium text-zinc-800 hover:bg-zinc-50"
          >
            Open CSV/JSON Ingestion
          </button>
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

  const strategyCounts = STRATEGIES.map((s) => {
    const count = allMatches.filter((m) => m.strategy === s.key).length;
    const pct = totalMatches > 0 ? (count * 100) / totalMatches : 0;
    return { ...s, count, pct };
  });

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

      {/* Match Strategy Distribution */}
      <section className="rounded-md border border-zinc-200 bg-white p-4 space-y-3">
        <div className="flex items-center justify-between">
          <h2 className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
            Match Strategy Distribution
          </h2>
          <span className="font-mono text-xs text-zinc-500 tabular-nums">
            {totalMatches} total matches
          </span>
        </div>

        <div className="h-1.5 w-full overflow-hidden rounded bg-zinc-100 flex">
          {strategyCounts.map((s) =>
            s.count > 0 ? (
              <div
                key={s.key}
                style={{ width: `${s.pct}%` }}
                className={s.barClass}
                title={`${s.label}: ${s.count} (${s.pct.toFixed(1)}%)`}
              />
            ) : null,
          )}
        </div>

        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-3 gap-x-6 gap-y-1 pt-1">
          {strategyCounts.map((s) => (
            <div
              key={s.key}
              className="flex items-center justify-between border-b border-zinc-100 py-1.5 text-xs"
            >
              <span className="flex items-center gap-2 font-mono text-zinc-700">
                <span className={`h-2 w-2 rounded-sm ${s.barClass}`} />
                <span>{s.label}</span>
              </span>
              <span className="font-mono tabular-nums text-zinc-950">
                {s.count}{' '}
                <span className="text-zinc-400">({s.pct.toFixed(0)}%)</span>
              </span>
            </div>
          ))}
        </div>
      </section>

      {/* Recent Reconciliation Matches Table */}
      <section className="rounded-md border border-zinc-200 bg-white overflow-hidden">
        <div className="border-b border-zinc-200 px-4 py-3 flex items-center justify-between">
          <h2 className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
            Recent Reconciliation Matches
          </h2>
          <span className="font-mono text-xs text-zinc-500">
            Latest {matches.length} records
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
              {matches.length === 0 ? (
                <tr>
                  <td colSpan={7} className="py-6 px-3 text-center text-xs text-zinc-500">
                    No reconciliation matches recorded yet. Click Run Reconciliation above to match ingested lines.
                  </td>
                </tr>
              ) : (
                matches.map((match) => {
                  const stmtRef = statementRefs[match.statementLineId] ?? match.statementLineId.slice(0, 8);
                  const jrnRef = match.journalEntryId
                    ? journalRefs[match.journalEntryId] ?? `STL-${match.id.slice(0, 8).toUpperCase()}`
                    : '—';

                  return (
                    <tr key={match.id} className="hover:bg-zinc-50/80">
                      <td className="py-2.5 px-3 font-mono text-xs text-zinc-900 whitespace-nowrap">
                        {stmtRef}
                      </td>
                      <td className="py-2.5 px-3 font-mono text-xs text-zinc-600 whitespace-nowrap">
                        {match.strategy}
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
                        {jrnRef === '—' ? (
                          <span className="font-mono text-xs text-zinc-400">—</span>
                        ) : (
                          <CopyableMono value={jrnRef} />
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

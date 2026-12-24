import { useEffect, useRef, useState } from 'react';
import { Upload } from 'lucide-react';
import {
  getInvoices,
  getStatements,
  uploadInvoices,
  uploadStatements,
  writeOffInvoice,
} from '../api/client';
import type {
  ExternalStatementLineDto,
  IngestionResponseDto,
  InternalInvoiceDto,
  InvoiceStatus,
  PaymentChannel,
  StatementMatchStatus,
} from '../api/types';
import {
  formatChannelLabel,
  formatDateOnly,
  formatLocalTimestamp,
  validateUploadFile,
} from '../lib/format';
import { ConfirmAuditModal } from '../components/ui/ConfirmAuditModal';
import { CopyableMono } from '../components/ui/CopyableMono';
import { ErrorBanner } from '../components/ui/ErrorBanner';
import { MoneyCell } from '../components/ui/MoneyCell';
import { SkeletonTable } from '../components/ui/SkeletonBlock';
import { StatusIndicator } from '../components/ui/StatusIndicator';

interface IngestionPageProps {
  refreshVersion: number;
  onDataMutated: () => void;
  onNotify: (tone: 'neutral' | 'success' | 'error', message: string) => void;
}

type ExplorerTab = 'invoices' | 'statements';

export function IngestionPage({
  refreshVersion,
  onDataMutated,
  onNotify,
}: IngestionPageProps) {
  const [activeTab, setActiveTab] = useState<ExplorerTab>('invoices');
  const [uploadingTarget, setUploadingTarget] = useState<'invoices' | 'statements' | null>(null);
  const [auditReport, setAuditReport] = useState<{
    target: 'Invoices' | 'Statements';
    data: IngestionResponseDto;
  } | null>(null);
  const [error, setError] = useState<unknown>(null);

  const [channelFilter, setChannelFilter] = useState<PaymentChannel | ''>('');
  const [invoiceStatusFilter, setInvoiceStatusFilter] = useState<InvoiceStatus | ''>('');
  const [statementStatusFilter, setStatementStatusFilter] = useState<StatementMatchStatus | ''>('');
  const [searchTerm, setSearchTerm] = useState('');
  const [page, setPage] = useState(1);
  const pageSize = 20;

  const [invoices, setInvoices] = useState<InternalInvoiceDto[]>([]);
  const [statements, setStatements] = useState<ExternalStatementLineDto[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [totalPages, setTotalPages] = useState(0);
  const [loading, setLoading] = useState(true);

  const [writeOffTarget, setWriteOffTarget] = useState<InternalInvoiceDto | null>(null);
  const [isWritingOff, setIsWritingOff] = useState(false);

  const invoiceInputRef = useRef<HTMLInputElement>(null);
  const statementInputRef = useRef<HTMLInputElement>(null);

  useEffect(() => {
    setPage(1);
  }, [activeTab, channelFilter, invoiceStatusFilter, statementStatusFilter, searchTerm]);

  useEffect(() => {
    let active = true;
    setLoading(true);

    const load = async () => {
      try {
        if (activeTab === 'invoices') {
          const res = await getInvoices({
            channel: channelFilter || undefined,
            status: invoiceStatusFilter || undefined,
            search: searchTerm.trim() || undefined,
            page,
            pageSize,
          });
          if (!active) return;
          setInvoices(res.items);
          setTotalCount(res.totalCount);
          setTotalPages(res.totalPages);
        } else {
          const res = await getStatements({
            channel: channelFilter || undefined,
            matchStatus: statementStatusFilter || undefined,
            page,
            pageSize,
          });
          if (!active) return;
          setStatements(res.items);
          setTotalCount(res.totalCount);
          setTotalPages(res.totalPages);
        }
      } catch (err) {
        if (active) setError(err);
      } finally {
        if (active) setLoading(false);
      }
    };

    void load();
    return () => {
      active = false;
    };
  }, [
    activeTab,
    channelFilter,
    invoiceStatusFilter,
    statementStatusFilter,
    searchTerm,
    page,
    refreshVersion,
  ]);

  const handleFileUpload = async (file: File, target: 'invoices' | 'statements') => {
    setError(null);
    const validationErr = validateUploadFile(file);
    if (validationErr) {
      setError(validationErr);
      return;
    }

    setUploadingTarget(target);
    try {
      const result =
        target === 'invoices' ? await uploadInvoices(file) : await uploadStatements(file);
      setAuditReport({
        target: target === 'invoices' ? 'Invoices' : 'Statements',
        data: result,
      });
      setActiveTab(target);
      onNotify(
        'success',
        `Imported ${result.importedCount} ${target} (${result.skippedDuplicateCount} duplicates skipped).`,
      );
      onDataMutated();
    } catch (err) {
      setError(err);
    } finally {
      setUploadingTarget(null);
    }
  };

  const handleDrop = (e: React.DragEvent, target: 'invoices' | 'statements') => {
    e.preventDefault();
    const file = e.dataTransfer.files?.[0];
    if (file) {
      void handleFileUpload(file, target);
    }
  };

  const handleWriteOffConfirm = async (reason: string) => {
    if (!writeOffTarget) return;
    setIsWritingOff(true);
    setError(null);

    try {
      const journal = await writeOffInvoice(writeOffTarget.id, { reason });
      onNotify('success', `Invoice ${writeOffTarget.invoiceNumber} written off (${journal.referenceCode}).`);
      setWriteOffTarget(null);
      onDataMutated();
    } catch (err) {
      setError(err);
    } finally {
      setIsWritingOff(false);
    }
  };

  const startItem = totalCount === 0 ? 0 : (page - 1) * pageSize + 1;
  const endItem = Math.min(page * pageSize, totalCount);

  return (
    <div className="space-y-5">
      <ErrorBanner error={error as Error | null} onDismiss={() => setError(null)} />

      {/* Compact Dual Upload Bar */}
      <section className="grid grid-cols-1 md:grid-cols-2 gap-4">
        <div
          onDragOver={(e) => e.preventDefault()}
          onDrop={(e) => handleDrop(e, 'invoices')}
          className="rounded-md border border-dashed border-zinc-300 bg-white p-4 flex items-center justify-between gap-4 hover:border-zinc-500 transition-colors"
        >
          <div className="space-y-0.5 min-w-0">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              Internal Invoices Upload
            </div>
            <p className="text-xs text-zinc-600">
              Drop <span className="font-mono">.csv</span> or <span className="font-mono">.json</span> (max 10 MB)
            </p>
          </div>
          <input
            ref={invoiceInputRef}
            type="file"
            accept=".csv,.json"
            className="hidden"
            onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) void handleFileUpload(file, 'invoices');
              e.target.value = '';
            }}
          />
          <button
            type="button"
            disabled={uploadingTarget !== null}
            onClick={() => invoiceInputRef.current?.click()}
            className="inline-flex h-8 shrink-0 items-center gap-1.5 rounded border border-zinc-300 bg-white px-3 text-xs font-medium text-zinc-800 hover:bg-zinc-50 disabled:opacity-50"
          >
            <Upload className="h-3.5 w-3.5" strokeWidth={1.5} />
            <span>{uploadingTarget === 'invoices' ? 'Uploading...' : 'Select File'}</span>
          </button>
        </div>

        <div
          onDragOver={(e) => e.preventDefault()}
          onDrop={(e) => handleDrop(e, 'statements')}
          className="rounded-md border border-dashed border-zinc-300 bg-white p-4 flex items-center justify-between gap-4 hover:border-zinc-500 transition-colors"
        >
          <div className="space-y-0.5 min-w-0">
            <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              External Bank / QRIS Statements
            </div>
            <p className="text-xs text-zinc-600">
              Idempotent SHA-256 ingestion (<span className="font-mono">.csv</span> / <span className="font-mono">.json</span>)
            </p>
          </div>
          <input
            ref={statementInputRef}
            type="file"
            accept=".csv,.json"
            className="hidden"
            onChange={(e) => {
              const file = e.target.files?.[0];
              if (file) void handleFileUpload(file, 'statements');
              e.target.value = '';
            }}
          />
          <button
            type="button"
            disabled={uploadingTarget !== null}
            onClick={() => statementInputRef.current?.click()}
            className="inline-flex h-8 shrink-0 items-center gap-1.5 rounded border border-zinc-300 bg-white px-3 text-xs font-medium text-zinc-800 hover:bg-zinc-50 disabled:opacity-50"
          >
            <Upload className="h-3.5 w-3.5" strokeWidth={1.5} />
            <span>{uploadingTarget === 'statements' ? 'Uploading...' : 'Select File'}</span>
          </button>
        </div>
      </section>

      {/* Ingestion Audit Report */}
      {auditReport && (
        <section className="rounded-md border border-zinc-200 bg-white overflow-hidden">
          <div className="border-b border-zinc-200 px-4 py-2.5 flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
              Ingestion Audit Report · {auditReport.target}
            </span>
            <button
              type="button"
              onClick={() => setAuditReport(null)}
              className="text-xs text-zinc-500 hover:text-zinc-950"
            >
              Dismiss
            </button>
          </div>
          <div className="grid grid-cols-3 divide-x divide-zinc-200 px-4 py-3 text-xs">
            <div className="pr-4">
              <div className="text-zinc-500">Imported</div>
              <div className="font-mono text-base font-semibold tabular-nums text-emerald-700">
                {auditReport.data.importedCount}
              </div>
            </div>
            <div className="px-4">
              <div className="text-zinc-500">Duplicates Skipped (Idempotency)</div>
              <div className="font-mono text-base font-semibold tabular-nums text-zinc-950">
                {auditReport.data.skippedDuplicateCount}
              </div>
            </div>
            <div className="pl-4">
              <div className="text-zinc-500">Row Errors</div>
              <div
                className={`font-mono text-base font-semibold tabular-nums ${
                  auditReport.data.rowErrors.length > 0 ? 'text-rose-700' : 'text-zinc-950'
                }`}
              >
                {auditReport.data.rowErrors.length}
              </div>
            </div>
          </div>

          {auditReport.data.rowErrors.length > 0 && (
            <div className="border-t border-zinc-200 overflow-x-auto">
              <table className="w-full text-left border-collapse">
                <thead>
                  <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                    <th className="py-2 px-3">Line</th>
                    <th className="py-2 px-3">Field / Raw</th>
                    <th className="py-2 px-3">Reason</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-zinc-100 text-xs">
                  {auditReport.data.rowErrors.map((err, idx) => (
                    <tr key={`${err.lineNumber}-${idx}`}>
                      <td className="py-2 px-3 font-mono tabular-nums text-zinc-900">
                        {err.lineNumber}
                      </td>
                      <td className="py-2 px-3 font-mono text-zinc-600">
                        {err.field}: {err.rawValue || '—'}
                      </td>
                      <td className="py-2 px-3 text-rose-700">{err.errorMessage}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )}
        </section>
      )}

      {/* Live Data Explorer */}
      {loading && invoices.length === 0 && statements.length === 0 ? (
        <SkeletonTable rows={8} />
      ) : (
        <section className="rounded-md border border-zinc-200 bg-white overflow-hidden">
          <div className="border-b border-zinc-200 px-4 py-2.5 flex flex-wrap items-center justify-between gap-3">
            <div className="flex items-center gap-1">
              <button
                type="button"
                onClick={() => setActiveTab('invoices')}
                className={`h-7 rounded px-3 text-xs font-medium transition-colors ${
                  activeTab === 'invoices'
                    ? 'bg-zinc-950 text-white'
                    : 'text-zinc-600 hover:bg-zinc-100 hover:text-zinc-950'
                }`}
              >
                Internal Invoices
              </button>
              <button
                type="button"
                onClick={() => setActiveTab('statements')}
                className={`h-7 rounded px-3 text-xs font-medium transition-colors ${
                  activeTab === 'statements'
                    ? 'bg-zinc-950 text-white'
                    : 'text-zinc-600 hover:bg-zinc-100 hover:text-zinc-950'
                }`}
              >
                External Statements
              </button>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <select
                aria-label="Filter by channel"
                value={channelFilter}
                onChange={(e) => setChannelFilter(e.target.value as PaymentChannel | '')}
                className="h-7 rounded border border-zinc-300 bg-white px-2 text-xs text-zinc-800 focus:border-zinc-950 focus:outline-none"
              >
                <option value="">All Channels</option>
                <option value="Qris">QRIS</option>
                <option value="BankTransfer">Bank Transfer</option>
                <option value="VirtualAccount">Virtual Account</option>
                <option value="Cash">Cash</option>
              </select>

              {activeTab === 'invoices' ? (
                <>
                  <select
                    aria-label="Filter by invoice status"
                    value={invoiceStatusFilter}
                    onChange={(e) => setInvoiceStatusFilter(e.target.value as InvoiceStatus | '')}
                    className="h-7 rounded border border-zinc-300 bg-white px-2 text-xs text-zinc-800 focus:border-zinc-950 focus:outline-none"
                  >
                    <option value="">All Statuses</option>
                    <option value="Unmatched">Unmatched</option>
                    <option value="PartiallySettled">Partially Settled</option>
                    <option value="Matched">Matched</option>
                    <option value="MatchedWithVariance">Matched w/ Variance</option>
                    <option value="WrittenOff">Written Off</option>
                  </select>
                  <input
                    type="search"
                    value={searchTerm}
                    onChange={(e) => setSearchTerm(e.target.value)}
                    placeholder="Search invoice #..."
                    className="h-7 w-44 rounded border border-zinc-300 bg-white px-2.5 text-xs text-zinc-900 placeholder:text-zinc-400 focus:border-zinc-950 focus:outline-none"
                  />
                </>
              ) : (
                <select
                  aria-label="Filter by statement match status"
                  value={statementStatusFilter}
                  onChange={(e) =>
                    setStatementStatusFilter(e.target.value as StatementMatchStatus | '')
                  }
                  className="h-7 rounded border border-zinc-300 bg-white px-2 text-xs text-zinc-800 focus:border-zinc-950 focus:outline-none"
                >
                  <option value="">All Statuses</option>
                  <option value="Unmatched">Unmatched</option>
                  <option value="Matched">Matched</option>
                  <option value="Disputed">Disputed</option>
                  <option value="Ignored">Ignored</option>
                </select>
              )}
            </div>
          </div>

          <div className="overflow-x-auto">
            {activeTab === 'invoices' ? (
              <table className="w-full text-left border-collapse">
                <thead>
                  <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                    <th className="py-2.5 px-3">Invoice</th>
                    <th className="py-2.5 px-3">Channel</th>
                    <th className="py-2.5 px-3">Issued</th>
                    <th className="py-2.5 px-3 text-right">Gross</th>
                    <th className="py-2.5 px-3 text-right">Settled</th>
                    <th className="py-2.5 px-3 text-right">Remaining</th>
                    <th className="py-2.5 px-3">Status</th>
                    <th className="py-2.5 px-3 text-right">Action</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-zinc-100 text-[13px]">
                  {invoices.length === 0 ? (
                    <tr>
                      <td colSpan={8} className="py-6 px-3 text-center text-xs text-zinc-500">
                        No invoices match the selected filters.
                      </td>
                    </tr>
                  ) : (
                    invoices.map((inv) => {
                      const canWriteOff =
                        inv.status === 'Unmatched' || inv.status === 'PartiallySettled';
                      return (
                        <tr key={inv.id} className="hover:bg-zinc-50/80">
                          <td className="py-2.5 px-3 whitespace-nowrap">
                            <div className="font-mono text-xs font-medium text-zinc-950">
                              {inv.invoiceNumber}
                            </div>
                            {inv.description && (
                              <div className="text-[11px] text-zinc-500 truncate max-w-[240px]">
                                {inv.description}
                              </div>
                            )}
                          </td>
                          <td className="py-2.5 px-3 font-mono text-xs text-zinc-600 whitespace-nowrap">
                            {formatChannelLabel(inv.channel)}
                          </td>
                          <td
                            className="py-2.5 px-3 text-xs text-zinc-600 whitespace-nowrap"
                            title={inv.issuedAtUtc}
                          >
                            {formatLocalTimestamp(inv.issuedAtUtc)}
                          </td>
                          <td className="py-2.5 px-3 text-right">
                            <MoneyCell amount={inv.grossAmount} currency={inv.currency} mutedZero={false} />
                          </td>
                          <td className="py-2.5 px-3 text-right">
                            <MoneyCell amount={inv.settledAmount} currency={inv.currency} />
                          </td>
                          <td className="py-2.5 px-3 text-right">
                            <MoneyCell amount={inv.remainingAmount} currency={inv.currency} />
                          </td>
                          <td className="py-2.5 px-3 whitespace-nowrap">
                            <StatusIndicator label={inv.status} />
                          </td>
                          <td className="py-2.5 px-3 text-right whitespace-nowrap">
                            {canWriteOff ? (
                              <button
                                type="button"
                                onClick={() => setWriteOffTarget(inv)}
                                className="text-xs font-medium text-rose-700 hover:text-rose-900 underline-offset-2 hover:underline"
                              >
                                Write-Off
                              </button>
                            ) : (
                              <span className="text-xs text-zinc-400">—</span>
                            )}
                          </td>
                        </tr>
                      );
                    })
                  )}
                </tbody>
              </table>
            ) : (
              <table className="w-full text-left border-collapse">
                <thead>
                  <tr className="border-b border-zinc-200 bg-zinc-50/80 text-[11px] font-medium uppercase tracking-wider text-zinc-500">
                    <th className="py-2.5 px-3">External Reference</th>
                    <th className="py-2.5 px-3">Channel</th>
                    <th className="py-2.5 px-3">Value Date</th>
                    <th className="py-2.5 px-3">Direction</th>
                    <th className="py-2.5 px-3 text-right">Amount</th>
                    <th className="py-2.5 px-3">Fingerprint (SHA-256)</th>
                    <th className="py-2.5 px-3">Status</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-zinc-100 text-[13px]">
                  {statements.length === 0 ? (
                    <tr>
                      <td colSpan={7} className="py-6 px-3 text-center text-xs text-zinc-500">
                        No statement lines match the selected filters.
                      </td>
                    </tr>
                  ) : (
                    statements.map((stmt) => (
                      <tr key={stmt.id} className="hover:bg-zinc-50/80">
                        <td className="py-2.5 px-3 font-mono text-xs font-medium text-zinc-950 whitespace-nowrap">
                          {stmt.externalReference}
                        </td>
                        <td className="py-2.5 px-3 font-mono text-xs text-zinc-600 whitespace-nowrap">
                          {formatChannelLabel(stmt.channel)}
                        </td>
                        <td
                          className="py-2.5 px-3 text-xs text-zinc-600 whitespace-nowrap"
                          title={stmt.valueDate}
                        >
                          {formatDateOnly(stmt.valueDate)}
                        </td>
                        <td className="py-2.5 px-3 font-mono text-xs text-zinc-600 whitespace-nowrap">
                          {stmt.direction}
                        </td>
                        <td className="py-2.5 px-3 text-right">
                          <MoneyCell amount={stmt.amount} currency={stmt.currency} mutedZero={false} />
                        </td>
                        <td className="py-2.5 px-3 whitespace-nowrap">
                          <CopyableMono value={stmt.fingerprint} truncate />
                        </td>
                        <td className="py-2.5 px-3 whitespace-nowrap">
                          <StatusIndicator label={stmt.matchStatus} />
                        </td>
                      </tr>
                    ))
                  )}
                </tbody>
              </table>
            )}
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
      )}

      <ConfirmAuditModal
        isOpen={writeOffTarget !== null}
        title="Confirm Invoice Write-Off"
        targetLabel={
          writeOffTarget
            ? `${writeOffTarget.invoiceNumber} · Remaining ${writeOffTarget.currency} ${writeOffTarget.remainingAmount.toLocaleString('en-US', { minimumFractionDigits: 2, maximumFractionDigits: 2 })}`
            : ''
        }
        description="Writing off this invoice marks its remaining balance as uncollectible and posts an immutable Write-Off Expense journal entry."
        confirmButtonLabel="Confirm Write-Off"
        isSubmitting={isWritingOff}
        onConfirm={handleWriteOffConfirm}
        onClose={() => setWriteOffTarget(null)}
      />
    </div>
  );
}

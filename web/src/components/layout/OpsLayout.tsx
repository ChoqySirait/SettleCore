import { useEffect, useRef, useState } from 'react';
import {
  AlertTriangle,
  BookOpen,
  ChevronUp,
  Database,
  ExternalLink,
  FileUp,
  LayoutGrid,
  Menu,
  Play,
  RefreshCw,
  RotateCcw,
} from 'lucide-react';
import { StatusIndicator } from '../ui/StatusIndicator';

export type WorkspaceTab = 'overview' | 'ingestion' | 'disputes' | 'ledger';

interface OpsLayoutProps {
  activeTab: WorkspaceTab;
  onSelectTab: (tab: WorkspaceTab) => void;
  openDisputeCount: number;
  hasTransactions: boolean;
  isLedgerBalanced: boolean | null;
  apiHealthy: boolean | null;
  onRetryHealth: () => void;
  onSeedDemo: () => Promise<void>;
  onResetWorkspace: () => Promise<void>;
  onRunReconciliation: () => Promise<void>;
  isSeeding: boolean;
  isResetting: boolean;
  isRunningRecon: boolean;
  children: React.ReactNode;
}

const NAV_ITEMS: { id: WorkspaceTab; label: string; icon: typeof LayoutGrid }[] = [
  { id: 'overview', label: 'Overview', icon: LayoutGrid },
  { id: 'ingestion', label: 'Ingestion & Explorer', icon: FileUp },
  { id: 'disputes', label: 'Dispute Queue', icon: AlertTriangle },
  { id: 'ledger', label: 'Ledger & Trial Balance', icon: BookOpen },
];

const PAGE_TITLES: Record<WorkspaceTab, string> = {
  overview: 'Operations Overview',
  ingestion: 'Ingestion & Data Explorer',
  disputes: 'Dispute Triage Workbench',
  ledger: 'Double-Entry Ledger & Trial Balance',
};

export function OpsLayout({
  activeTab,
  onSelectTab,
  openDisputeCount,
  hasTransactions,
  isLedgerBalanced,
  apiHealthy,
  onRetryHealth,
  onSeedDemo,
  onResetWorkspace,
  onRunReconciliation,
  isSeeding,
  isResetting,
  isRunningRecon,
  children,
}: OpsLayoutProps) {
  const [mobileMenuOpen, setMobileMenuOpen] = useState(false);
  const [sandboxOpen, setSandboxOpen] = useState(false);
  const sandboxRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    const handleClickOutside = (e: MouseEvent) => {
      if (sandboxRef.current && !sandboxRef.current.contains(e.target as Node)) {
        setSandboxOpen(false);
      }
    };

    if (sandboxOpen) {
      document.addEventListener('mousedown', handleClickOutside);
    }

    return () => document.removeEventListener('mousedown', handleClickOutside);
  }, [sandboxOpen]);

  const openApiDocsUrl =
    ((import.meta.env?.VITE_API_TARGET as string | undefined)?.replace(/\/+$/, '') ||
      'http://localhost:5093') + '/scalar/v1';

  const isBusy = isSeeding || isResetting || isRunningRecon;

  const renderNavContent = () => (
    <div className="flex flex-col justify-between h-full">
      <div>
        <div className="border-b border-zinc-200 px-4 py-3.5 shrink-0">
          <div className="font-mono text-sm font-semibold tracking-tight text-zinc-950">
            SettleCore
          </div>
          <div className="mt-0.5 text-[10px] font-semibold uppercase tracking-widest text-zinc-500">
            LEDGER OPS
          </div>
        </div>

        <nav className="p-2 space-y-0.5" aria-label="Primary navigation">
          {NAV_ITEMS.map((item) => {
            const Icon = item.icon;
            const isActive = activeTab === item.id;
            return (
              <button
                key={item.id}
                type="button"
                onClick={() => {
                  onSelectTab(item.id);
                  setMobileMenuOpen(false);
                }}
                className={`flex w-full items-center justify-between rounded px-2.5 py-2 text-[13px] transition-colors ${
                  isActive
                    ? 'border-l-2 border-zinc-950 bg-zinc-100 font-medium text-zinc-950'
                    : 'border-l-2 border-transparent text-zinc-600 hover:bg-zinc-50 hover:text-zinc-950'
                }`}
              >
                <span className="flex items-center gap-2.5">
                  <Icon className="h-4 w-4 shrink-0" strokeWidth={1.5} />
                  <span>{item.label}</span>
                </span>
                {item.id === 'disputes' && openDisputeCount > 0 && (
                  <span className="font-mono text-xs font-semibold tabular-nums text-rose-700">
                    {openDisputeCount}
                  </span>
                )}
              </button>
            );
          })}
        </nav>
      </div>

      <div className="border-t border-zinc-200 p-3.5 space-y-2.5 shrink-0">
        <div className="relative" ref={sandboxRef}>
          {sandboxOpen && (
            <div className="absolute bottom-full left-0 right-0 mb-1.5 rounded-md border border-zinc-200 bg-white py-1 shadow-lg z-40">
              <div className="px-2.5 py-1 text-[10px] font-semibold uppercase tracking-wider text-zinc-400">
                Dev Sandbox
              </div>
              <button
                type="button"
                disabled={isBusy}
                onClick={() => {
                  setSandboxOpen(false);
                  void onSeedDemo();
                }}
                className="flex w-full items-center gap-2 px-2.5 py-1.5 text-xs text-zinc-700 hover:bg-zinc-50 hover:text-zinc-950 disabled:opacity-50"
              >
                <Database className="h-3.5 w-3.5 text-zinc-400" strokeWidth={1.5} />
                <span>{isSeeding ? 'Loading...' : 'Load Sample Data'}</span>
              </button>
              <button
                type="button"
                disabled={isBusy}
                onClick={() => {
                  setSandboxOpen(false);
                  void onResetWorkspace();
                }}
                className="flex w-full items-center gap-2 px-2.5 py-1.5 text-xs text-rose-700 hover:bg-rose-50 disabled:opacity-50"
              >
                <RotateCcw className="h-3.5 w-3.5 text-rose-500" strokeWidth={1.5} />
                <span>{isResetting ? 'Resetting...' : 'Reset Workspace'}</span>
              </button>
            </div>
          )}

          <button
            type="button"
            onClick={() => setSandboxOpen((prev) => !prev)}
            className="flex w-full items-center justify-between rounded border border-zinc-200 bg-white px-2.5 py-1.5 text-xs text-zinc-600 hover:bg-zinc-50 hover:text-zinc-950 transition-colors"
          >
            <span className="flex items-center gap-1.5">
              <Database className="h-3.5 w-3.5 text-zinc-400" strokeWidth={1.5} />
              <span>Sandbox</span>
            </span>
            <ChevronUp
              className={`h-3.5 w-3.5 text-zinc-400 transition-transform ${
                sandboxOpen ? 'rotate-180' : ''
              }`}
              strokeWidth={1.5}
            />
          </button>
        </div>

        <a
          href={openApiDocsUrl}
          target="_blank"
          rel="noreferrer"
          className="flex items-center justify-between rounded border border-zinc-200 bg-zinc-50 px-2.5 py-1.5 text-xs text-zinc-700 hover:bg-zinc-100 hover:text-zinc-950 transition-colors"
        >
          <span>OpenAPI Docs</span>
          <ExternalLink className="h-3.5 w-3.5 text-zinc-400" strokeWidth={1.5} />
        </a>

        <div className="flex items-center justify-between pt-0.5">
          <StatusIndicator
            label={
              apiHealthy === null
                ? 'Checking API...'
                : apiHealthy
                  ? 'API Connected'
                  : 'API Unreachable'
            }
            tone={apiHealthy === null ? 'zinc' : apiHealthy ? 'emerald' : 'rose'}
          />
          {apiHealthy === false && (
            <button
              type="button"
              onClick={onRetryHealth}
              title="Retry API connection"
              className="text-zinc-500 hover:text-zinc-950 p-1 rounded"
            >
              <RefreshCw className="h-3.5 w-3.5" strokeWidth={1.5} />
            </button>
          )}
        </div>
      </div>
    </div>
  );

  return (
    <div className="h-screen overflow-hidden flex bg-zinc-50 text-zinc-950">
      {/* Desktop fixed sidebar */}
      <aside className="hidden md:flex md:flex-col w-[224px] shrink-0 border-r border-zinc-200 bg-white h-full">
        {renderNavContent()}
      </aside>

      {/* Mobile slide-over drawer */}
      {mobileMenuOpen && (
        <div className="fixed inset-0 z-40 flex md:hidden">
          <div
            className="fixed inset-0 bg-zinc-950/30"
            onClick={() => setMobileMenuOpen(false)}
          />
          <aside className="relative z-50 w-[224px] bg-white border-r border-zinc-200 h-full">
            {renderNavContent()}
          </aside>
        </div>
      )}

      {/* Independently scrollable main column */}
      <div className="flex-1 min-w-0 flex flex-col h-full overflow-hidden">
        <header className="h-[52px] shrink-0 border-b border-zinc-200 bg-white px-4 lg:px-6 flex items-center justify-between gap-4">
          <div className="flex items-center gap-3 min-w-0">
            <button
              type="button"
              onClick={() => setMobileMenuOpen(true)}
              aria-label="Open navigation"
              className="md:hidden text-zinc-600 hover:text-zinc-950 p-1 rounded border border-zinc-200"
            >
              <Menu className="h-4 w-4" strokeWidth={1.5} />
            </button>
            <h1 className="text-base font-semibold tracking-tight text-zinc-950 truncate">
              {PAGE_TITLES[activeTab]}
            </h1>
            {isLedgerBalanced !== null && (
              <div className="hidden sm:flex items-center border-l border-zinc-200 pl-3">
                <StatusIndicator
                  label={isLedgerBalanced ? 'Trial Balance: Balanced' : 'Trial Balance: Unbalanced'}
                  tone={isLedgerBalanced ? 'emerald' : 'rose'}
                />
              </div>
            )}
          </div>

          <div className="flex items-center gap-2 shrink-0">
            <button
              type="button"
              onClick={onRunReconciliation}
              disabled={!hasTransactions || isBusy}
              title={
                !hasTransactions
                  ? 'Ingest invoices or statements before running reconciliation'
                  : 'Run deterministic multi-stage reconciliation'
              }
              className="inline-flex h-8 items-center gap-1.5 rounded bg-zinc-950 px-3 text-xs font-medium text-white hover:bg-zinc-800 disabled:opacity-40 disabled:cursor-not-allowed"
            >
              <Play className="h-3.5 w-3.5" strokeWidth={1.5} />
              <span>{isRunningRecon ? 'Running...' : 'Run Reconciliation'}</span>
            </button>
          </div>
        </header>

        <main className="flex-1 overflow-y-auto p-4 lg:p-6">
          <div className="max-w-[1400px] w-full mx-auto space-y-5">
            {children}
          </div>
        </main>
      </div>
    </div>
  );
}

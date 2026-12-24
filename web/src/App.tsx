import { useCallback, useEffect, useRef, useState } from 'react';
import {
  getHealth,
  getReconciliationSummary,
  resetDevelopmentData,
  runReconciliation,
  seedDemoData,
} from './api/client';
import { OpsLayout, type WorkspaceTab } from './components/layout/OpsLayout';
import { ErrorBanner } from './components/ui/ErrorBanner';
import { ToastContainer, type ToastMessage } from './components/ui/ToastContainer';
import { DisputesPage } from './pages/DisputesPage';
import { IngestionPage } from './pages/IngestionPage';
import { LedgerPage } from './pages/LedgerPage';
import { OverviewPage } from './pages/OverviewPage';

export default function App() {
  const [activeTab, setActiveTab] = useState<WorkspaceTab>('overview');
  const [refreshVersion, setRefreshVersion] = useState(0);
  const [focusJournalId, setFocusJournalId] = useState<string | null>(null);

  const [apiHealthy, setApiHealthy] = useState<boolean | null>(null);
  const [openDisputeCount, setOpenDisputeCount] = useState(0);
  const [hasTransactions, setHasTransactions] = useState(false);
  const [isLedgerBalanced, setIsLedgerBalanced] = useState<boolean | null>(null);

  const [isSeeding, setIsSeeding] = useState(false);
  const [isResetting, setIsResetting] = useState(false);
  const [isRunningRecon, setIsRunningRecon] = useState(false);
  const [globalError, setGlobalError] = useState<unknown>(null);
  const [toasts, setToasts] = useState<ToastMessage[]>([]);
  const nextToastId = useRef(1);

  const pushToast = useCallback((tone: ToastMessage['tone'], message: string) => {
    const id = nextToastId.current++;
    setToasts((prev) => [...prev, { id, tone, message }]);
    window.setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 4500);
  }, []);

  const dismissToast = useCallback((id: number) => {
    setToasts((prev) => prev.filter((t) => t.id !== id));
  }, []);

  const checkHealth = useCallback(async () => {
    try {
      const res = await getHealth();
      setApiHealthy(res.status === 'Healthy');
    } catch {
      setApiHealthy(false);
    }
  }, []);

  const refreshShellMetrics = useCallback(async () => {
    try {
      const summary = await getReconciliationSummary();
      setOpenDisputeCount(summary.openDisputeCount);
      setHasTransactions(summary.totalInvoices > 0 || summary.totalStatements > 0);
      setIsLedgerBalanced(summary.isLedgerBalanced);
    } catch {
      // Errors are surfaced by the active workspace page
    }
  }, []);

  useEffect(() => {
    void checkHealth();
  }, [checkHealth]);

  useEffect(() => {
    void refreshShellMetrics();
  }, [refreshShellMetrics, refreshVersion]);

  const triggerRefresh = useCallback(() => {
    setRefreshVersion((v) => v + 1);
  }, []);

  const handleSeedDemo = async () => {
    setIsSeeding(true);
    setGlobalError(null);
    try {
      const res = await seedDemoData(42);
      pushToast(
        'success',
        `Loaded ${res.seededInvoicesCount} invoices & ${res.seededStatementsCount} statements (skipped ${res.skippedDuplicateInvoicesCount} dup invoices, ${res.skippedDuplicateStatementsCount} dup statements).`,
      );
      triggerRefresh();
    } catch (err) {
      setGlobalError(err);
    } finally {
      setIsSeeding(false);
    }
  };

  const handleResetWorkspace = async () => {
    setIsResetting(true);
    setGlobalError(null);
    try {
      await resetDevelopmentData();
      pushToast('neutral', 'Workspace reset complete. Chart of Accounts preserved.');
      triggerRefresh();
    } catch (err) {
      setGlobalError(err);
    } finally {
      setIsResetting(false);
    }
  };

  const handleRunReconciliation = async () => {
    setIsRunningRecon(true);
    setGlobalError(null);
    try {
      const res = await runReconciliation();
      pushToast(
        'success',
        `Matched: ${res.matchedCount} · Disputed: ${res.disputedCount} · Ignored: ${res.ignoredCount} · Journals: ${res.journalEntriesPosted}`,
      );
      triggerRefresh();
    } catch (err) {
      setGlobalError(err);
    } finally {
      setIsRunningRecon(false);
    }
  };

  const handleInspectJournal = useCallback((journalId: string) => {
    setFocusJournalId(journalId);
    setActiveTab('ledger');
  }, []);

  return (
    <>
      <OpsLayout
        activeTab={activeTab}
        onSelectTab={setActiveTab}
        openDisputeCount={openDisputeCount}
        hasTransactions={hasTransactions}
        isLedgerBalanced={isLedgerBalanced}
        apiHealthy={apiHealthy}
        onRetryHealth={checkHealth}
        onSeedDemo={handleSeedDemo}
        onResetWorkspace={handleResetWorkspace}
        onRunReconciliation={handleRunReconciliation}
        isSeeding={isSeeding}
        isResetting={isResetting}
        isRunningRecon={isRunningRecon}
      >
        <ErrorBanner
          error={globalError as Error | null}
          onDismiss={() => setGlobalError(null)}
        />

        {activeTab === 'overview' && (
          <OverviewPage
            refreshVersion={refreshVersion}
            onNavigate={setActiveTab}
            onInspectJournal={handleInspectJournal}
            onSeedDemo={handleSeedDemo}
            isSeeding={isSeeding}
          />
        )}

        {activeTab === 'ingestion' && (
          <IngestionPage
            refreshVersion={refreshVersion}
            onDataMutated={triggerRefresh}
            onNotify={pushToast}
          />
        )}

        {activeTab === 'disputes' && (
          <DisputesPage
            refreshVersion={refreshVersion}
            onResolved={triggerRefresh}
            onNotify={pushToast}
          />
        )}

        {activeTab === 'ledger' && (
          <LedgerPage
            refreshVersion={refreshVersion}
            focusJournalId={focusJournalId}
            onClearFocusJournal={() => setFocusJournalId(null)}
            onMutated={triggerRefresh}
            onNotify={pushToast}
          />
        )}
      </OpsLayout>

      <ToastContainer toasts={toasts} onDismiss={dismissToast} />
    </>
  );
}

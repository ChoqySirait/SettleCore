import { useCallback, useEffect, useState } from 'react';
import {
  getHealth,
  getReconciliationSummary,
  runReconciliation,
  seedDemoData,
} from './api/client';
import { OpsLayout, type WorkspaceTab } from './components/layout/OpsLayout';
import { ErrorBanner } from './components/ui/ErrorBanner';
import { DisputesPage } from './pages/DisputesPage';
import { IngestionPage } from './pages/IngestionPage';
import { LedgerPage } from './pages/LedgerPage';
import { OverviewPage } from './pages/OverviewPage';

export default function App() {
  const [activeTab, setActiveTab] = useState<WorkspaceTab>('overview');
  const [refreshVersion, setRefreshVersion] = useState(0);

  const [apiHealthy, setApiHealthy] = useState<boolean | null>(null);
  const [openDisputeCount, setOpenDisputeCount] = useState(0);
  const [isLedgerBalanced, setIsLedgerBalanced] = useState<boolean | null>(null);

  const [isSeeding, setIsSeeding] = useState(false);
  const [isRunningRecon, setIsRunningRecon] = useState(false);
  const [feedbackStrip, setFeedbackStrip] = useState<string | null>(null);
  const [globalError, setGlobalError] = useState<unknown>(null);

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
      setFeedbackStrip(
        `Seeded ${res.seededInvoicesCount} invoices & ${res.seededStatementsCount} statements (skipped ${res.skippedDuplicateInvoicesCount} duplicate invoices, ${res.skippedDuplicateStatementsCount} duplicate statements).`,
      );
      triggerRefresh();
    } catch (err) {
      setGlobalError(err);
    } finally {
      setIsSeeding(false);
    }
  };

  const handleRunReconciliation = async () => {
    setIsRunningRecon(true);
    setGlobalError(null);
    try {
      const res = await runReconciliation();
      setFeedbackStrip(
        `Matched: ${res.matchedCount} · Disputed: ${res.disputedCount} · Ignored: ${res.ignoredCount} · Duplicates Skipped: ${res.skippedDuplicatesCount} · Journals Posted: ${res.journalEntriesPosted}`,
      );
      triggerRefresh();
    } catch (err) {
      setGlobalError(err);
    } finally {
      setIsRunningRecon(false);
    }
  };

  return (
    <OpsLayout
      activeTab={activeTab}
      onSelectTab={setActiveTab}
      openDisputeCount={openDisputeCount}
      isLedgerBalanced={isLedgerBalanced}
      apiHealthy={apiHealthy}
      onRetryHealth={checkHealth}
      onSeedDemo={handleSeedDemo}
      onRunReconciliation={handleRunReconciliation}
      isSeeding={isSeeding}
      isRunningRecon={isRunningRecon}
      feedbackStrip={feedbackStrip}
      onDismissFeedback={() => setFeedbackStrip(null)}
    >
      <ErrorBanner
        error={globalError as Error | null}
        onDismiss={() => setGlobalError(null)}
      />

      {activeTab === 'overview' && (
        <OverviewPage
          refreshVersion={refreshVersion}
          onNavigate={setActiveTab}
          onSeedDemo={handleSeedDemo}
          isSeeding={isSeeding}
        />
      )}

      {activeTab === 'ingestion' && (
        <IngestionPage
          refreshVersion={refreshVersion}
          onDataMutated={triggerRefresh}
        />
      )}

      {activeTab === 'disputes' && (
        <DisputesPage
          refreshVersion={refreshVersion}
          onResolved={triggerRefresh}
        />
      )}

      {activeTab === 'ledger' && (
        <LedgerPage
          refreshVersion={refreshVersion}
          onMutated={triggerRefresh}
        />
      )}
    </OpsLayout>
  );
}

export type PaymentChannel = 'Qris' | 'BankTransfer' | 'VirtualAccount' | 'Cash';
export type AccountType = 'Asset' | 'Liability' | 'Equity' | 'Revenue' | 'Expense';
export type EntrySide = 'Debit' | 'Credit';
export type StatementDirection = 'Inflow' | 'Outflow';
export type InvoiceStatus =
  | 'Unmatched'
  | 'PartiallySettled'
  | 'Matched'
  | 'MatchedWithVariance'
  | 'WrittenOff';
export type StatementMatchStatus = 'Unmatched' | 'Matched' | 'Disputed' | 'Ignored';
export type MatchStrategy =
  | 'Exact'
  | 'MdrTolerance'
  | 'UniqueCodeVariance'
  | 'BatchSettlement'
  | 'ManualResolution'
  | 'PartialSettlement';

export type ShortfallAccountCode = '5100' | '5200';

export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
  errorCode?: string;
}

export interface HealthResponse {
  status: string;
  service: string;
  timestampUtc: string;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

export interface RowParseError {
  lineNumber: number;
  field: string;
  rawValue: string;
  errorMessage: string;
}

export interface IngestionResponseDto {
  importedCount: number;
  skippedDuplicateCount: number;
  skippedDuplicateFingerprintsCount: number;
  rowErrors: RowParseError[];
}

export interface DemoSeedResponseDto {
  seed: number;
  seededInvoicesCount: number;
  seededStatementsCount: number;
  skippedDuplicateInvoicesCount: number;
  skippedDuplicateStatementsCount: number;
}

export interface ReconciliationRunOptionsDto {
  mdrRoundingTolerance?: number;
  maxUniqueCodeVariance?: number;
  maxSettlementWindowDays?: number;
  batchSettlementLookbackDays?: number;
}

export interface ReconciliationExecutionSummaryDto {
  totalStatementsProcessed: number;
  matchedCount: number;
  matchesByStrategy: Record<MatchStrategy, number>;
  disputedCount: number;
  ignoredCount: number;
  skippedDuplicatesCount: number;
  journalEntriesPosted: number;
  totalGrossAmount: number;
  totalSettledAmount: number;
  totalMdrExpense: number;
  totalVarianceIncome: number;
  currency: string;
  warnings: string[];
}

export interface ReconciliationDashboardSummaryDto {
  totalInvoices: number;
  invoicesByStatus: Record<InvoiceStatus, number>;
  totalInvoiceGrossAmount: number;
  totalInvoiceSettledAmount: number;
  totalStatements: number;
  statementsByStatus: Record<StatementMatchStatus, number>;
  openDisputeCount: number;
  autoMatchRatePercentage: number;
  totalSettledCash: number;
  totalMdrExpense: number;
  totalVarianceIncome: number;
  isLedgerBalanced: boolean;
  currency: string;
}

export interface InternalInvoiceDto {
  id: string;
  invoiceNumber: string;
  channel: PaymentChannel;
  grossAmount: number;
  settledAmount: number;
  remainingAmount: number;
  currency: string;
  issuedAtUtc: string;
  status: InvoiceStatus;
  resolutionReason: string | null;
  description?: string | null;
}

export interface ExternalStatementLineDto {
  id: string;
  channel: PaymentChannel;
  externalReference: string;
  valueDate: string;
  amount: number;
  currency: string;
  direction: StatementDirection;
  matchStatus: StatementMatchStatus;
  fingerprint: string;
  disputeReason: string | null;
}

export interface ReconciliationMatchDto {
  id: string;
  statementLineId: string;
  invoiceIds: string[];
  strategy: MatchStrategy;
  expectedGrossTotal: number;
  actualSettledAmount: number;
  varianceAmount: number;
  currency: string;
  journalEntryId: string | null;
  matchedAtUtc: string;
  notes: string | null;
}

export interface DisputeCandidateInvoiceDto {
  invoiceId: string;
  invoiceNumber: string;
  channel: PaymentChannel;
  remainingAmount: number;
  currency: string;
  issuedAtUtc: string;
  amountVariance: number;
  absoluteVariance: number;
}

export interface DisputeQueueItemDto {
  statement: ExternalStatementLineDto;
  candidateInvoices: DisputeCandidateInvoiceDto[];
}

export interface ResolveDisputeRequestDto {
  invoiceIds: string[];
  auditReason: string;
  shortfallAccountCode?: ShortfallAccountCode;
}

export interface WriteOffInvoiceRequestDto {
  reason: string;
}

export interface AccountBalanceDto {
  id: string;
  code: string;
  name: string;
  type: AccountType;
  normalBalance: EntrySide;
  currency: string;
  isActive: boolean;
  totalDebits: number;
  totalCredits: number;
  netBalance: number;
}

export interface JournalLineDto {
  accountId: string;
  side: EntrySide;
  amount: number;
  currency: string;
  memo: string | null;
}

export interface JournalEntryDto {
  id: string;
  referenceCode: string;
  postedAtUtc: string;
  description: string;
  reversesEntryId: string | null;
  isReversal: boolean;
  totalDebits: number;
  totalCredits: number;
  currency: string;
  lines: JournalLineDto[];
}

export interface ReverseJournalRequestDto {
  reason: string;
}

export interface TrialBalanceDto {
  asOfUtc: string;
  currency: string;
  accounts: AccountBalanceDto[];
  grandTotalDebits: number;
  grandTotalCredits: number;
  isBalanced: boolean;
}

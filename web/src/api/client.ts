import type {
  AccountBalanceDto,
  DemoSeedResponseDto,
  DisputeQueueItemDto,
  ExternalStatementLineDto,
  HealthResponse,
  IngestionResponseDto,
  InternalInvoiceDto,
  InvoiceStatus,
  JournalEntryDto,
  MatchStrategy,
  PagedResult,
  PaymentChannel,
  ProblemDetails,
  ReconciliationDashboardSummaryDto,
  ReconciliationExecutionSummaryDto,
  ReconciliationMatchDto,
  ReconciliationRunOptionsDto,
  ResolveDisputeRequestDto,
  ReverseJournalRequestDto,
  StatementDirection,
  StatementMatchStatus,
  TrialBalanceDto,
  WriteOffInvoiceRequestDto,
} from './types';

export class ApiError extends Error {
  public readonly status: number;
  public readonly title: string;
  public readonly detail: string;
  public readonly errorCode?: string;

  constructor(status: number, title: string, detail: string, errorCode?: string) {
    super(detail || title);
    this.name = 'ApiError';
    this.status = status;
    this.title = title;
    this.detail = detail;
    this.errorCode = errorCode;
  }
}

export async function parseApiErrorResponse(response: Response): Promise<ApiError> {
  const fallbackTitle = response.statusText || 'Request failed';
  try {
    const contentType = response.headers.get('content-type') ?? '';
    if (contentType.includes('json')) {
      const problem = (await response.json()) as ProblemDetails;
      return new ApiError(
        problem.status ?? response.status,
        problem.title ?? fallbackTitle,
        problem.detail ?? fallbackTitle,
        problem.errorCode,
      );
    }

    const text = await response.text();
    return new ApiError(response.status, fallbackTitle, text || fallbackTitle);
  } catch {
    return new ApiError(response.status, fallbackTitle, fallbackTitle);
  }
}

const BASE_URL = (import.meta.env?.VITE_API_BASE_URL as string | undefined)?.replace(/\/+$/, '') ?? '';

function buildUrl(path: string, query?: Record<string, string | number | boolean | undefined>): string {
  const url = `${BASE_URL}${path}`;
  if (!query) {
    return url;
  }

  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== '') {
      params.set(key, String(value));
    }
  }

  const qs = params.toString();
  return qs ? `${url}?${qs}` : url;
}

async function requestJson<T>(input: string, init?: RequestInit): Promise<T> {
  const response = await fetch(input, init);
  if (!response.ok) {
    throw await parseApiErrorResponse(response);
  }

  return (await response.json()) as T;
}

export function getHealth(): Promise<HealthResponse> {
  return requestJson<HealthResponse>(buildUrl('/health'));
}

export function seedDemoData(seed = 42, reset = false): Promise<DemoSeedResponseDto> {
  return requestJson<DemoSeedResponseDto>(
    buildUrl('/api/v1/demo/seed', { seed, reset: reset ? true : undefined }),
    {
      method: 'POST',
    },
  );
}

export function resetDevelopmentData(): Promise<{ status: string; preserved: string }> {
  return requestJson<{ status: string; preserved: string }>(buildUrl('/api/dev/reset'), {
    method: 'POST',
  });
}

export function uploadInvoices(file: File): Promise<IngestionResponseDto> {
  const formData = new FormData();
  formData.append('file', file);
  return requestJson<IngestionResponseDto>(buildUrl('/api/v1/ingestion/invoices'), {
    method: 'POST',
    body: formData,
  });
}

export function uploadStatements(file: File): Promise<IngestionResponseDto> {
  const formData = new FormData();
  formData.append('file', file);
  return requestJson<IngestionResponseDto>(buildUrl('/api/v1/ingestion/statements'), {
    method: 'POST',
    body: formData,
  });
}

export function runReconciliation(
  options?: ReconciliationRunOptionsDto,
): Promise<ReconciliationExecutionSummaryDto> {
  return requestJson<ReconciliationExecutionSummaryDto>(buildUrl('/api/v1/reconciliation/run'), {
    method: 'POST',
    headers: options ? { 'Content-Type': 'application/json' } : undefined,
    body: options ? JSON.stringify(options) : undefined,
  });
}

export function getReconciliationSummary(): Promise<ReconciliationDashboardSummaryDto> {
  return requestJson<ReconciliationDashboardSummaryDto>(buildUrl('/api/v1/reconciliation/summary'));
}

export function getMatches(params?: {
  strategy?: MatchStrategy;
  channel?: PaymentChannel;
  page?: number;
  pageSize?: number;
}): Promise<PagedResult<ReconciliationMatchDto>> {
  return requestJson<PagedResult<ReconciliationMatchDto>>(
    buildUrl('/api/v1/reconciliation/matches', params),
  );
}

export function getInvoices(params?: {
  status?: InvoiceStatus;
  channel?: PaymentChannel;
  search?: string;
  page?: number;
  pageSize?: number;
}): Promise<PagedResult<InternalInvoiceDto>> {
  return requestJson<PagedResult<InternalInvoiceDto>>(buildUrl('/api/v1/invoices', params));
}

export function getStatements(params?: {
  matchStatus?: StatementMatchStatus;
  channel?: PaymentChannel;
  direction?: StatementDirection;
  page?: number;
  pageSize?: number;
}): Promise<PagedResult<ExternalStatementLineDto>> {
  return requestJson<PagedResult<ExternalStatementLineDto>>(buildUrl('/api/v1/statements', params));
}

export function getDisputes(): Promise<DisputeQueueItemDto[]> {
  return requestJson<DisputeQueueItemDto[]>(buildUrl('/api/v1/disputes'));
}

export function resolveDispute(
  statementLineId: string,
  payload: ResolveDisputeRequestDto,
): Promise<ReconciliationMatchDto> {
  return requestJson<ReconciliationMatchDto>(
    buildUrl(`/api/v1/disputes/${statementLineId}/resolve`),
    {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(payload),
    },
  );
}

export function writeOffInvoice(
  invoiceId: string,
  payload: WriteOffInvoiceRequestDto,
): Promise<JournalEntryDto> {
  return requestJson<JournalEntryDto>(buildUrl(`/api/v1/invoices/${invoiceId}/write-off`), {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  });
}

export function getLedgerAccounts(): Promise<AccountBalanceDto[]> {
  return requestJson<AccountBalanceDto[]>(buildUrl('/api/v1/ledger/accounts'));
}

export function getJournalEntries(params?: {
  search?: string;
  onlyReversals?: boolean;
  page?: number;
  pageSize?: number;
}): Promise<PagedResult<JournalEntryDto>> {
  return requestJson<PagedResult<JournalEntryDto>>(buildUrl('/api/v1/ledger/entries', params));
}

export function reverseJournalEntry(
  entryId: string,
  payload: ReverseJournalRequestDto,
): Promise<JournalEntryDto> {
  return requestJson<JournalEntryDto>(buildUrl(`/api/v1/ledger/entries/${entryId}/reverse`), {
    method: 'POST',
    headers: { 'Content-Type': 'application/json' },
    body: JSON.stringify(payload),
  });
}

export function getTrialBalance(): Promise<TrialBalanceDto> {
  return requestJson<TrialBalanceDto>(buildUrl('/api/v1/ledger/trial-balance'));
}

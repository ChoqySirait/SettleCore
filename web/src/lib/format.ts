import type {
  InvoiceStatus,
  MatchStrategy,
  PaymentChannel,
  StatementMatchStatus,
} from '../api/types';

const MAX_UPLOAD_SIZE_BYTES = 10 * 1024 * 1024;
const ALLOWED_EXTENSIONS = ['.csv', '.json'];

export interface StrategyVisualMeta {
  key: MatchStrategy;
  label: string;
  dotClass: string;
  barClass: string;
}

export const STRATEGY_ORDER: MatchStrategy[] = [
  'Exact',
  'MdrTolerance',
  'UniqueCodeVariance',
  'BatchSettlement',
  'PartialSettlement',
  'ManualResolution',
];

export const STRATEGY_META: Record<MatchStrategy, StrategyVisualMeta> = {
  Exact: {
    key: 'Exact',
    label: 'Exact Match',
    dotClass: 'bg-zinc-900',
    barClass: 'bg-zinc-900',
  },
  MdrTolerance: {
    key: 'MdrTolerance',
    label: 'MDR Tolerance',
    dotClass: 'bg-sky-700',
    barClass: 'bg-sky-700',
  },
  UniqueCodeVariance: {
    key: 'UniqueCodeVariance',
    label: 'Unique Code',
    dotClass: 'bg-emerald-700',
    barClass: 'bg-emerald-700',
  },
  BatchSettlement: {
    key: 'BatchSettlement',
    label: 'Batch',
    dotClass: 'bg-amber-600',
    barClass: 'bg-amber-600',
  },
  PartialSettlement: {
    key: 'PartialSettlement',
    label: 'Partial',
    dotClass: 'bg-zinc-400',
    barClass: 'bg-zinc-400',
  },
  ManualResolution: {
    key: 'ManualResolution',
    label: 'Manual',
    dotClass: 'bg-violet-700',
    barClass: 'bg-violet-700',
  },
};

export const CHANNEL_LABELS: Record<PaymentChannel, string> = {
  Qris: 'QRIS',
  BankTransfer: 'Bank Transfer',
  VirtualAccount: 'Virtual Account',
  Cash: 'Cash',
};

export const INVOICE_STATUS_LABELS: Record<InvoiceStatus, string> = {
  Unmatched: 'Unmatched',
  PartiallySettled: 'Partially Settled',
  Matched: 'Matched',
  MatchedWithVariance: 'Matched w/ Variance',
  WrittenOff: 'Written Off',
};

export const STATEMENT_STATUS_LABELS: Record<StatementMatchStatus, string> = {
  Unmatched: 'Unmatched',
  Matched: 'Matched',
  Disputed: 'Disputed',
  Ignored: 'Ignored',
};

export function formatStrategyLabel(strategy: MatchStrategy): string {
  return STRATEGY_META[strategy]?.label ?? strategy;
}

export function formatChannelLabel(channel: PaymentChannel): string {
  return CHANNEL_LABELS[channel] ?? channel;
}

export function formatStatusLabel(status: string): string {
  if (status in INVOICE_STATUS_LABELS) {
    return INVOICE_STATUS_LABELS[status as InvoiceStatus];
  }

  if (status in STATEMENT_STATUS_LABELS) {
    return STATEMENT_STATUS_LABELS[status as StatementMatchStatus];
  }

  return status;
}

export function formatMoneyParts(
  amount: number,
  currency = 'IDR',
  options?: { showSign?: boolean },
): { signPrefix: string; currency: string; numeric: string } {
  const numeric = new Intl.NumberFormat('en-US', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(Math.abs(amount));

  const signPrefix =
    amount < 0 ? '-' : options?.showSign && amount > 0 ? '+' : '';

  return { signPrefix, currency, numeric };
}

export function formatCurrency(
  amount: number,
  currency = 'IDR',
  options?: { showSign?: boolean },
): string {
  const parts = formatMoneyParts(amount, currency, options);
  return `${parts.signPrefix}${parts.currency} ${parts.numeric}`;
}

export function formatPercentage(value: number): string {
  return `${value.toFixed(1)}%`;
}

export function formatLocalTimestamp(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) {
    return iso;
  }

  const datePart = new Intl.DateTimeFormat('en-GB', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
  }).format(date);

  const timePart = new Intl.DateTimeFormat('en-GB', {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
  }).format(date);

  // Offset in minutes east of UTC (WIB = +420)
  const offsetMinutes = -date.getTimezoneOffset();
  const tzLabel =
    offsetMinutes === 420
      ? 'WIB'
      : offsetMinutes === 480
        ? 'WITA'
        : offsetMinutes === 540
          ? 'WIT'
          : offsetMinutes === 0
            ? 'UTC'
            : `UTC${offsetMinutes >= 0 ? '+' : '-'}${Math.floor(Math.abs(offsetMinutes) / 60)}`;

  return `${datePart} · ${timePart} ${tzLabel}`;
}

export function formatUtcTimestamp(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) {
    return iso;
  }

  return date.toISOString().replace('T', ' ').slice(0, 19) + 'Z';
}

export function formatDateOnly(dateStr: string): string {
  const parsed = new Date(`${dateStr.slice(0, 10)}T00:00:00Z`);
  if (Number.isNaN(parsed.getTime())) {
    return dateStr.slice(0, 10);
  }

  return new Intl.DateTimeFormat('en-GB', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
  }).format(parsed);
}

export function truncateHash(hash: string, prefixLen = 8, suffixLen = 6): string {
  if (hash.length <= prefixLen + suffixLen + 3) {
    return hash;
  }

  return `${hash.slice(0, prefixLen)}...${hash.slice(-suffixLen)}`;
}

export function validateUploadFile(file: File): string | null {
  if (file.size === 0) {
    return 'Selected file is empty.';
  }

  if (file.size > MAX_UPLOAD_SIZE_BYTES) {
    return 'File exceeds the maximum allowed size of 10 MB.';
  }

  const lowerName = file.name.toLowerCase();
  const hasAllowedExtension = ALLOWED_EXTENSIONS.some((ext) => lowerName.endsWith(ext));
  if (!hasAllowedExtension) {
    return 'Unsupported file type. Only .csv and .json files are accepted.';
  }

  return null;
}

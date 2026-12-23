const MAX_UPLOAD_SIZE_BYTES = 10 * 1024 * 1024;
const ALLOWED_EXTENSIONS = ['.csv', '.json'];

export function formatCurrency(
  amount: number,
  currency = 'IDR',
  options?: { showSign?: boolean },
): string {
  const absFormatted = new Intl.NumberFormat('en-US', {
    minimumFractionDigits: currency === 'IDR' ? 0 : 2,
    maximumFractionDigits: 2,
  }).format(Math.abs(amount));

  const prefix =
    amount < 0 ? '-' : options?.showSign && amount > 0 ? '+' : '';

  return `${prefix}${currency} ${absFormatted}`;
}

export function formatPercentage(value: number): string {
  return `${value.toFixed(1)}%`;
}

export function formatUtcTimestamp(iso: string): string {
  const date = new Date(iso);
  if (Number.isNaN(date.getTime())) {
    return iso;
  }

  return date.toISOString().replace('T', ' ').slice(0, 19) + 'Z';
}

export function formatDateOnly(dateStr: string): string {
  return dateStr.slice(0, 10);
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

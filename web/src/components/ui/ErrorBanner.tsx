import { AlertCircle, X } from 'lucide-react';
import type { ApiError } from '../../api/client';

interface ErrorBannerProps {
  error: ApiError | Error | string | null;
  onDismiss?: () => void;
}

export function ErrorBanner({ error, onDismiss }: ErrorBannerProps) {
  if (!error) {
    return null;
  }

  let title = 'Operation failed';
  let detail = '';
  let errorCode: string | undefined;
  let status: number | undefined;

  if (typeof error === 'string') {
    detail = error;
  } else if ('title' in error && 'detail' in error) {
    title = error.title;
    detail = error.detail;
    errorCode = error.errorCode;
    status = error.status;
  } else {
    detail = error.message;
  }

  return (
    <div
      role="alert"
      className="flex items-start justify-between gap-3 rounded border border-rose-200 bg-rose-50/70 px-3.5 py-2.5 text-rose-950"
    >
      <div className="flex items-start gap-2.5 min-w-0">
        <AlertCircle className="w-4 h-4 text-rose-700 mt-0.5 shrink-0" strokeWidth={1.5} />
        <div className="min-w-0 space-y-0.5">
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-xs font-semibold text-rose-950">{title}</span>
            {status !== undefined && (
              <span className="font-mono text-[11px] text-rose-700">HTTP {status}</span>
            )}
            {errorCode && (
              <span className="font-mono text-[11px] bg-white border border-rose-200 text-rose-800 px-1.5 py-0.5 rounded">
                {errorCode}
              </span>
            )}
          </div>
          {detail && <p className="text-xs text-rose-800 break-words">{detail}</p>}
        </div>
      </div>
      {onDismiss && (
        <button
          type="button"
          onClick={onDismiss}
          aria-label="Dismiss error"
          className="text-rose-600 hover:text-rose-900 p-0.5 rounded"
        >
          <X className="w-4 h-4" strokeWidth={1.5} />
        </button>
      )}
    </div>
  );
}

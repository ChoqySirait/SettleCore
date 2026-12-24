import { useEffect, useState } from 'react';
import { X } from 'lucide-react';
import type { EntrySide } from '../../api/types';
import { MoneyCell } from './MoneyCell';

export interface ModalPreviewLine {
  accountName: string;
  side: EntrySide;
  amount: number;
  currency: string;
}

interface ConfirmAuditModalProps {
  isOpen: boolean;
  title: string;
  description: string;
  targetLabel: string;
  confirmButtonLabel: string;
  reasonLabel?: string;
  reasonPlaceholder?: string;
  previewLines?: ModalPreviewLine[];
  isSubmitting?: boolean;
  onConfirm: (reason: string) => Promise<void> | void;
  onClose: () => void;
}

export function ConfirmAuditModal({
  isOpen,
  title,
  description,
  targetLabel,
  confirmButtonLabel,
  reasonLabel = 'Audit Reason (Required)',
  reasonPlaceholder = 'e.g., Duplicate payout settlement or confirmed chargeback',
  previewLines,
  isSubmitting = false,
  onConfirm,
  onClose,
}: ConfirmAuditModalProps) {
  const [reason, setReason] = useState('');
  const [validationError, setValidationError] = useState<string | null>(null);

  useEffect(() => {
    if (isOpen) {
      setReason('');
      setValidationError(null);
    }
  }, [isOpen]);

  if (!isOpen) {
    return null;
  }

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    const trimmed = reason.trim();
    if (!trimmed) {
      setValidationError('An explicit audit reason is required.');
      return;
    }

    setValidationError(null);
    await onConfirm(trimmed);
  };

  return (
    <div
      className="fixed inset-0 z-50 flex items-center justify-center bg-zinc-950/40 p-4"
      role="dialog"
      aria-modal="true"
      aria-labelledby="audit-modal-title"
    >
      <div className="w-full max-w-lg rounded-md border border-zinc-200 bg-white shadow-lg">
        <div className="flex items-center justify-between border-b border-zinc-200 px-4 py-3">
          <h2 id="audit-modal-title" className="text-sm font-semibold text-zinc-950">
            {title}
          </h2>
          <button
            type="button"
            onClick={onClose}
            disabled={isSubmitting}
            aria-label="Close modal"
            className="text-zinc-400 hover:text-zinc-900 p-0.5 rounded"
          >
            <X className="w-4 h-4" strokeWidth={1.5} />
          </button>
        </div>

        <form onSubmit={handleSubmit} className="p-4 space-y-4">
          <div className="space-y-2">
            <div className="rounded border border-zinc-200 bg-zinc-50 px-3 py-2 font-mono text-xs text-zinc-800">
              {targetLabel}
            </div>
            <p className="text-xs leading-relaxed text-zinc-600">{description}</p>
          </div>

          {previewLines && previewLines.length > 0 && (
            <div className="space-y-1.5">
              <div className="text-[11px] font-semibold uppercase tracking-wider text-zinc-500">
                Compensating Reversal Preview
              </div>
              <div className="rounded border border-zinc-200 bg-zinc-50 overflow-hidden">
                <table className="w-full text-left border-collapse">
                  <thead>
                    <tr className="border-b border-zinc-200 bg-zinc-100/70 text-[10px] font-semibold uppercase tracking-wider text-zinc-500">
                      <th className="py-1.5 px-2.5">Account</th>
                      <th className="py-1.5 px-2.5 text-right">Debit</th>
                      <th className="py-1.5 px-2.5 text-right">Credit</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-zinc-100 bg-white text-xs">
                    {previewLines.map((line, i) => (
                      <tr key={i}>
                        <td className="py-1.5 px-2.5 font-mono text-zinc-800">
                          {line.accountName}
                        </td>
                        <td className="py-1.5 px-2.5 text-right">
                          {line.side === 'Debit' ? (
                            <MoneyCell amount={line.amount} currency={line.currency} mutedZero={false} />
                          ) : (
                            <span className="font-mono text-zinc-300">—</span>
                          )}
                        </td>
                        <td className="py-1.5 px-2.5 text-right">
                          {line.side === 'Credit' ? (
                            <MoneyCell amount={line.amount} currency={line.currency} mutedZero={false} />
                          ) : (
                            <span className="font-mono text-zinc-300">—</span>
                          )}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          )}

          <div className="space-y-1.5">
            <label htmlFor="audit-reason-input" className="block text-[11px] font-semibold uppercase tracking-wider text-zinc-600">
              {reasonLabel}
            </label>
            <input
              id="audit-reason-input"
              type="text"
              value={reason}
              onChange={(e) => setReason(e.target.value)}
              placeholder={reasonPlaceholder}
              disabled={isSubmitting}
              autoFocus
              className="w-full rounded border border-zinc-300 bg-white px-3 py-2 text-sm text-zinc-950 placeholder:text-zinc-400 focus:border-zinc-950 focus:outline-none"
            />
            {validationError && (
              <p className="text-xs text-rose-700">{validationError}</p>
            )}
          </div>

          <div className="flex items-center justify-end gap-2 pt-2 border-t border-zinc-100">
            <button
              type="button"
              onClick={onClose}
              disabled={isSubmitting}
              className="h-8 rounded border border-zinc-300 bg-white px-3 text-xs font-medium text-zinc-800 hover:bg-zinc-50 disabled:opacity-50"
            >
              Cancel
            </button>
            <button
              type="submit"
              disabled={isSubmitting || !reason.trim()}
              className="h-8 rounded bg-rose-700 px-3 text-xs font-medium text-white hover:bg-rose-800 disabled:opacity-50 disabled:cursor-not-allowed"
            >
              {isSubmitting ? 'Posting...' : confirmButtonLabel}
            </button>
          </div>
        </form>
      </div>
    </div>
  );
}

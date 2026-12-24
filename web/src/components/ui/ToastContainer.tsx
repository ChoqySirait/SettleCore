import { X } from 'lucide-react';

export interface ToastMessage {
  id: number;
  tone: 'neutral' | 'success' | 'error';
  message: string;
}

interface ToastContainerProps {
  toasts: ToastMessage[];
  onDismiss: (id: number) => void;
}

const DOT_TONES: Record<ToastMessage['tone'], string> = {
  neutral: 'bg-zinc-700',
  success: 'bg-emerald-600',
  error: 'bg-rose-600',
};

export function ToastContainer({ toasts, onDismiss }: ToastContainerProps) {
  if (toasts.length === 0) {
    return null;
  }

  return (
    <div
      aria-live="polite"
      className="fixed bottom-4 right-4 z-50 flex flex-col gap-2 max-w-md w-full pointer-events-none px-4 sm:px-0"
    >
      {toasts.map((toast) => (
        <div
          key={toast.id}
          className="pointer-events-auto flex items-start justify-between gap-3 rounded-md border border-zinc-300 bg-white px-3.5 py-2.5 text-xs text-zinc-900"
        >
          <div className="flex items-start gap-2 min-w-0">
            <span
              className={`mt-1 h-1.5 w-1.5 rounded-full shrink-0 ${DOT_TONES[toast.tone]}`}
              aria-hidden="true"
            />
            <span className="font-mono leading-relaxed break-words">{toast.message}</span>
          </div>
          <button
            type="button"
            onClick={() => onDismiss(toast.id)}
            aria-label="Dismiss notification"
            className="text-zinc-400 hover:text-zinc-900 p-0.5 rounded shrink-0"
          >
            <X className="h-3.5 w-3.5" strokeWidth={1.5} />
          </button>
        </div>
      ))}
    </div>
  );
}

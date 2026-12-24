import { formatStatusLabel } from '../../lib/format';

export type StatusTone = 'emerald' | 'amber' | 'rose' | 'zinc';

interface StatusIndicatorProps {
  label: string;
  tone?: StatusTone;
}

const TONE_DOT_CLASSES: Record<StatusTone, string> = {
  emerald: 'bg-emerald-600',
  amber: 'bg-amber-600',
  rose: 'bg-rose-600',
  zinc: 'bg-zinc-400',
};

export function inferStatusTone(status: string): StatusTone {
  switch (status) {
    case 'Matched':
    case 'Balanced':
    case 'Connected':
      return 'emerald';
    case 'MatchedWithVariance':
    case 'PartiallySettled':
      return 'amber';
    case 'Disputed':
    case 'Unbalanced':
    case 'Reversal':
    case 'Unreachable':
      return 'rose';
    default:
      return 'zinc';
  }
}

export function StatusIndicator({ label, tone }: StatusIndicatorProps) {
  const resolvedTone = tone ?? inferStatusTone(label);
  const displayLabel = formatStatusLabel(label);

  return (
    <span className="inline-flex items-center gap-1.5 text-xs font-medium text-zinc-800 whitespace-nowrap">
      <span className={`h-1.5 w-1.5 rounded-full shrink-0 ${TONE_DOT_CLASSES[resolvedTone]}`} aria-hidden="true" />
      <span>{displayLabel}</span>
    </span>
  );
}

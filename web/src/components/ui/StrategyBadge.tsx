import type { MatchStrategy } from '../../api/types';
import { STRATEGY_META } from '../../lib/format';

interface StrategyBadgeProps {
  strategy: MatchStrategy;
}

export function StrategyBadge({ strategy }: StrategyBadgeProps) {
  const meta = STRATEGY_META[strategy] ?? {
    key: strategy,
    label: strategy,
    dotClass: 'bg-zinc-500',
    barClass: 'bg-zinc-500',
  };

  return (
    <span className="inline-flex items-center gap-1.5 rounded border border-zinc-200 bg-zinc-50 px-2 py-0.5 text-[11px] font-medium text-zinc-700 whitespace-nowrap">
      <span className={`h-1.5 w-1.5 rounded-full shrink-0 ${meta.dotClass}`} aria-hidden="true" />
      <span>{meta.label}</span>
    </span>
  );
}

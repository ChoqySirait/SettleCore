import { formatMoneyParts } from '../../lib/format';

interface MoneyCellProps {
  amount: number;
  currency?: string;
  showSign?: boolean;
  mutedZero?: boolean;
  className?: string;
}

export function MoneyCell({
  amount,
  currency = 'IDR',
  showSign = false,
  mutedZero = true,
  className = '',
}: MoneyCellProps) {
  const { signPrefix, currency: curr, numeric } = formatMoneyParts(amount, currency, { showSign });

  let valueColorClass = 'text-zinc-950';
  if (amount === 0 && mutedZero) {
    valueColorClass = 'text-zinc-400';
  } else if (showSign) {
    if (amount > 0) {
      valueColorClass = 'text-emerald-700';
    } else if (amount < 0) {
      valueColorClass = 'text-amber-700';
    }
  }

  return (
    <span className={`font-mono tabular-nums text-right whitespace-nowrap ${valueColorClass} ${className}`}>
      {signPrefix && <span>{signPrefix}</span>}
      <span className="text-[11px] font-normal text-zinc-400 mr-1">{curr}</span>
      <span>{numeric}</span>
    </span>
  );
}

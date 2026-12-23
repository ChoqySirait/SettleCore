import { formatCurrency } from '../../utils/formatters';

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
  let colorClass = 'text-zinc-950';

  if (amount === 0 && mutedZero) {
    colorClass = 'text-zinc-400';
  } else if (showSign) {
    if (amount > 0) {
      colorClass = 'text-emerald-700';
    } else if (amount < 0) {
      colorClass = 'text-amber-700';
    }
  }

  return (
    <span className={`font-mono tabular-nums text-right whitespace-nowrap ${colorClass} ${className}`}>
      {formatCurrency(amount, currency, { showSign })}
    </span>
  );
}

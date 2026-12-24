import type { EntrySide, ShortfallAccountCode } from '../api/types';

export interface JournalPreviewLine {
  accountName: string;
  side: EntrySide;
  amount: number;
}

export interface JournalPreview {
  lines: JournalPreviewLine[];
  variance: number;
  totalDebits: number;
  totalCredits: number;
  isBalanced: boolean;
}

export function buildResolutionJournalPreview(
  expectedGross: number,
  actualSettled: number,
  shortfallAccountCode: ShortfallAccountCode = '5200',
): JournalPreview {
  const round2 = (n: number) => Math.round(n * 100) / 100;
  const gross = round2(expectedGross);
  const actual = round2(actualSettled);
  const variance = round2(actual - gross);

  const lines: JournalPreviewLine[] = [
    {
      accountName: '1010 · Cash & Bank Settlement',
      side: 'Debit',
      amount: actual,
    },
  ];

  if (variance < 0) {
    const shortfallLabel =
      shortfallAccountCode === '5100'
        ? '5100 · Payment Gateway MDR Expense'
        : '5200 · Uncollectible Write-Off Expense';

    lines.push({
      accountName: shortfallLabel,
      side: 'Debit',
      amount: round2(Math.abs(variance)),
    });
  }

  lines.push({
    accountName: '1100 · Accounts Receivable - Sales Clearing',
    side: 'Credit',
    amount: gross,
  });

  if (variance > 0) {
    lines.push({
      accountName: '4100 · Payment Variance Income',
      side: 'Credit',
      amount: variance,
    });
  }

  const totalDebits = round2(
    lines.filter((l) => l.side === 'Debit').reduce((sum, l) => sum + l.amount, 0),
  );
  const totalCredits = round2(
    lines.filter((l) => l.side === 'Credit').reduce((sum, l) => sum + l.amount, 0),
  );

  return {
    lines,
    variance,
    totalDebits,
    totalCredits,
    isBalanced: totalDebits === totalCredits && totalDebits > 0,
  };
}

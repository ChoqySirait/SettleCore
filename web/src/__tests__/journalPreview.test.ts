import { describe, expect, it } from 'vitest';
import { buildResolutionJournalPreview } from '../utils/journalPreview';

describe('buildResolutionJournalPreview', () => {
  it('builds a 2-line balanced journal for exact match', () => {
    const preview = buildResolutionJournalPreview(100000, 100000);

    expect(preview.variance).toBe(0);
    expect(preview.lines).toHaveLength(2);
    expect(preview.totalDebits).toBe(100000);
    expect(preview.totalCredits).toBe(100000);
    expect(preview.isBalanced).toBe(true);
  });

  it('defaults negative variance shortfall to 5200 Write-Off Expense', () => {
    const preview = buildResolutionJournalPreview(100000, 99300);

    expect(preview.variance).toBe(-700);
    expect(preview.lines).toHaveLength(3);
    expect(preview.lines.some((l) => l.accountName.startsWith('5200') && l.side === 'Debit')).toBe(true);
    expect(preview.totalDebits).toBe(100000);
    expect(preview.totalCredits).toBe(100000);
    expect(preview.isBalanced).toBe(true);
  });

  it('supports explicit 5100 MDR Expense override for negative variance', () => {
    const preview = buildResolutionJournalPreview(100000, 99300, '5100');

    expect(preview.variance).toBe(-700);
    expect(preview.lines.some((l) => l.accountName.startsWith('5100') && l.side === 'Debit')).toBe(true);
    expect(preview.totalDebits).toBe(100000);
    expect(preview.totalCredits).toBe(100000);
    expect(preview.isBalanced).toBe(true);
  });

  it('builds a 3-line balanced journal for positive unique-code variance', () => {
    const preview = buildResolutionJournalPreview(150000, 150214);

    expect(preview.variance).toBe(214);
    expect(preview.lines).toHaveLength(3);
    expect(preview.lines.filter((l) => l.side === 'Credit')).toHaveLength(2);
    expect(preview.totalDebits).toBe(150214);
    expect(preview.totalCredits).toBe(150214);
    expect(preview.isBalanced).toBe(true);
  });
});

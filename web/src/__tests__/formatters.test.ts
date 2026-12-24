import { describe, expect, it } from 'vitest';
import {
  formatChannelLabel,
  formatCurrency,
  formatPercentage,
  formatStatusLabel,
  formatStrategyLabel,
  truncateHash,
  validateUploadFile,
} from '../utils/formatters';

describe('formatters', () => {
  it('formats IDR currency amounts consistently with 2 decimal places', () => {
    expect(formatCurrency(150000, 'IDR')).toBe('IDR 150,000.00');
    expect(formatCurrency(3352524.5, 'IDR')).toBe('IDR 3,352,524.50');
    expect(formatCurrency(214, 'IDR', { showSign: true })).toBe('+IDR 214.00');
    expect(formatCurrency(-700, 'IDR', { showSign: true })).toBe('-IDR 700.00');
    expect(formatCurrency(0, 'IDR', { showSign: true })).toBe('IDR 0.00');
  });

  it('maps raw enums to human-readable labels', () => {
    expect(formatStrategyLabel('Exact')).toBe('Exact Match');
    expect(formatStrategyLabel('MdrTolerance')).toBe('MDR Tolerance');
    expect(formatStrategyLabel('UniqueCodeVariance')).toBe('Unique Code');
    expect(formatStrategyLabel('BatchSettlement')).toBe('Batch');
    expect(formatStrategyLabel('PartialSettlement')).toBe('Partial');
    expect(formatStrategyLabel('ManualResolution')).toBe('Manual');

    expect(formatChannelLabel('Qris')).toBe('QRIS');
    expect(formatChannelLabel('BankTransfer')).toBe('Bank Transfer');
    expect(formatStatusLabel('MatchedWithVariance')).toBe('Matched w/ Variance');
    expect(formatStatusLabel('PartiallySettled')).toBe('Partially Settled');
  });

  it('formats percentage and truncates SHA-256 hashes cleanly', () => {
    expect(formatPercentage(94.12)).toBe('94.1%');
    const hash = 'a'.repeat(64);
    expect(truncateHash(hash)).toBe('aaaaaaaa...aaaaaa');
    expect(truncateHash('SHORT-REF')).toBe('SHORT-REF');
  });

  it('validates upload files for extension and 10MB cap', () => {
    const validCsv = new File(['a,b\n1,2'], 'statements.csv', { type: 'text/csv' });
    const validJson = new File(['[]'], 'invoices.json', { type: 'application/json' });
    const invalidExt = new File(['hello'], 'malware.exe', { type: 'application/octet-stream' });
    const emptyFile = new File([], 'empty.csv', { type: 'text/csv' });
    const oversized = { name: 'huge.csv', size: 10 * 1024 * 1024 + 1 } as File;

    expect(validateUploadFile(validCsv)).toBeNull();
    expect(validateUploadFile(validJson)).toBeNull();
    expect(validateUploadFile(invalidExt)).toContain('.csv and .json');
    expect(validateUploadFile(emptyFile)).toContain('empty');
    expect(validateUploadFile(oversized)).toContain('10 MB');
  });
});

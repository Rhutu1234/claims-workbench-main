import { describe, expect, it } from 'vitest';
import { currency, statusLabel, statuses } from './ui';

describe('Workbench UI formatting', () => {
  it('formats amounts with the market currency instead of mixing currencies', () => {
    expect(currency(1234567.89, 'SGD')).toBe('SGD 1,234,567.89');
  });

  it('provides labels for every claim status', () => {
    expect(statuses).toHaveLength(6);
    expect(statusLabel.UnderReview).toBe('Under review');
    expect(statusLabel.AwaitingRepairer).toBe('Awaiting repairer');
  });
});

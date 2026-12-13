import { Component, input } from '@angular/core';
import type { Status } from './api';

export const statuses: Status[] = ['Submitted', 'UnderReview', 'AwaitingRepairer', 'Approved', 'Declined', 'Closed'];
export const statusLabel: Record<Status, string> = {
  Submitted: 'Submitted', UnderReview: 'Under review', AwaitingRepairer: 'Awaiting repairer',
  Approved: 'Approved', Declined: 'Declined', Closed: 'Closed'
};

@Component({
  selector: 'status-chip',
  template: '<span class="status-chip" [attr.data-status]="status()"><span></span>{{ labels[status()] }}</span>'
})
export class StatusChip {
  readonly status = input.required<Status>();
  protected readonly labels = statusLabel;
}

export function currency(amount: number, code: string): string {
  const value = new Intl.NumberFormat('en-US', { maximumFractionDigits: 2 }).format(amount);
  return code + ' ' + value;
}

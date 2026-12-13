import { TestBed } from '@angular/core/testing';
import { MatDialogRef } from '@angular/material/dialog';
import { of } from 'rxjs';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ClaimsApi, Policy } from './api';
import { ClaimForm } from './claim-form';

describe('ClaimForm', () => {
  const policy: Policy = {
    id: 12,
    number: 'POL-SG-001',
    type: 'Motor',
    market: 'SG',
    currency: 'SGD',
    claimant: 'Daniel Lim',
    email: 'daniel@example.invalid',
    phone: '+65 0000 0000',
    effectiveDate: '2026-01-01',
    expiryDate: '2026-12-31',
    coverageLimit: 10000,
  };

  let close: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    close = vi.fn();
    TestBed.configureTestingModule({
      imports: [ClaimForm],
      providers: [
        {
          provide: ClaimsApi,
          useValue: {
            policies: () => of([policy]),
            create: vi.fn(),
          },
        },
        {
          provide: MatDialogRef,
          useValue: { close, disableClose: false },
        },
      ],
    });
  });

  it('starts with invalid required fields', () => {
    const fixture = TestBed.createComponent(ClaimForm);
    fixture.detectChanges();

    expect(fixture.componentInstance.form.invalid).toBe(true);
  });

  it('uses the selected policy coverage and market currency', () => {
    const fixture = TestBed.createComponent(ClaimForm);
    fixture.detectChanges();

    fixture.componentInstance.form.controls.policyId.setValue(policy.id);
    fixture.detectChanges();

    expect(fixture.componentInstance.selectedPolicy()?.number).toBe('POL-SG-001');
    expect(fixture.componentInstance.selectedPolicy()?.currency).toBe('SGD');
  });

  it('rejects submission until required fields are complete', async () => {
    const fixture = TestBed.createComponent(ClaimForm);
    fixture.detectChanges();

    await fixture.componentInstance.submit();

    expect(fixture.componentInstance.error()).toBe('Complete the required fields.');
    expect(close).not.toHaveBeenCalled();
  });
});

import { HttpErrorResponse } from '@angular/common/http';
import { of, throwError } from 'rxjs';
import { describe, expect, it } from 'vitest';
import { errorText, load } from './api';

describe('Claims API helpers', () => {
  it('returns the first validation error from ProblemDetails', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'Request invalid', errors: { ClaimedAmount: ['Enter a positive amount.'] } },
    });

    expect(errorText(error)).toBe('Enter a positive amount.');
  });

  it('maps stale writes and network failures to adjuster-readable messages', () => {
    expect(errorText(new HttpErrorResponse({ status: 409, error: { title: 'This claim changed.' } })))
      .toBe('This claim changed.');
    expect(errorText(new HttpErrorResponse({ status: 0 })))
      .toBe('The workbench is temporarily unavailable. Try again.');
  });

  it('exposes loading and ready states for successful reads', () => {
    const states: unknown[] = [];

    load(of('ok')).subscribe(state => states.push(state));

    expect(states).toEqual([
      { state: 'loading' },
      { state: 'ready', data: 'ok' },
    ]);
  });

  it('exposes an error state for failed reads', () => {
    const states: unknown[] = [];

    load(throwError(() => new HttpErrorResponse({ status: 404, error: { title: 'Claim not found.' } })))
      .subscribe(state => states.push(state));

    expect(states).toEqual([
      { state: 'loading' },
      { state: 'error', message: 'Claim not found.' },
    ]);
  });
});

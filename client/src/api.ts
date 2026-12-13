import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, startWith } from 'rxjs';

export type Status = 'Submitted' | 'UnderReview' | 'AwaitingRepairer' | 'Approved' | 'Declined' | 'Closed';
export type ClaimType = 'Motor' | 'Property';
export type Priority = 'Normal' | 'High';
export interface Market { code: string; name: string; currency: string }
export interface Row {
  id: number; number: string; title: string; type: ClaimType; status: Status; priority: Priority;
  claimant: string; market: string; currency: string; claimedAmount: number; outstanding: number; updatedAt: string;
}
export interface ClaimPage { items: Row[]; total: number; page: number; pageSize: number }
export interface Filter { search: string; market: string; status: string; type: string; priority: string; page: number }
export interface Summary {
  total: number; open: number; awaitingRepairer: number; highPriority: number;
  outstanding: { currency: string; amount: number }[];
}
export interface Policy {
  id: number; number: string; type: ClaimType; market: string; currency: string; claimant: string;
  email: string; phone: string; effectiveDate: string; expiryDate: string; coverageLimit: number;
}
export interface Details {
  claim: Row; policy: Policy; description: string; incidentDate: string; createdAt: string;
  repairer: string | null; approvedAmount: number; paidAmount: number; rowVersion: string; allowedStatuses: Status[];
}
export interface History {
  id: number; kind: string; title: string; remarks: string | null; changedBy: string; changedAt: string;
  fromStatus: Status | null; toStatus: Status | null; amount: number | null;
}
export interface ClaimDocument { id: number; name: string; contentType: string; sizeBytes: number; uploadedAt: string }
export interface Message { id: number; recipient: string; subject: string; body: string; createdAt: string; status: string }
export interface NewClaim {
  policyId: number; title: string; description: string; incidentDate: string;
  claimedAmount: number; priority: Priority; repairer: string;
}
export interface StatusChange { status: Status; rowVersion: string; remarks: string; approvedAmount: number | null }
export type Remote<T> = { state: 'loading' } | { state: 'error'; message: string } | { state: 'ready'; data: T };

@Injectable({ providedIn: 'root' })
export class ClaimsApi {
  private readonly http = inject(HttpClient);
  markets() { return this.http.get<Market[]>('/api/markets'); }
  policies() { return this.http.get<Policy[]>('/api/policies'); }
  summary(market: string) {
    return this.http.get<Summary>('/api/dashboard/summary', { params: market ? { market } : {} });
  }
  list(filter: Filter) {
    let params = new HttpParams();
    for (const [key, value] of Object.entries(filter)) if (value) params = params.set(key, value);
    return this.http.get<ClaimPage>('/api/claims', { params });
  }
  details(id: number) { return this.http.get<Details>(this.url(id)); }
  create(claim: NewClaim) { return this.http.post<Details>('/api/claims', claim); }
  status(id: number, update: StatusChange) { return this.http.patch<Details>(this.url(id, '/status'), update); }
  payment(id: number, rowVersion: string, amount: number, reference: string) {
    return this.http.post<Details>(this.url(id, '/payments'), { rowVersion, amount, reference });
  }
  history(id: number) { return this.http.get<History[]>(this.url(id, '/history')); }
  documents(id: number) { return this.http.get<ClaimDocument[]>(this.url(id, '/documents')); }
  upload(id: number, file: File) {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<ClaimDocument>(this.url(id, '/documents'), form);
  }
  downloadUrl(id: number, document: number) { return this.url(id, '/documents/' + document); }
  messages(id: number) { return this.http.get<Message[]>(this.url(id, '/messages')); }
  message(id: number, subject: string, body: string) {
    return this.http.post<Message>(this.url(id, '/messages'), { subject, body });
  }
  private url(id: number, endpoint = '') { return '/api/claims/' + encodeURIComponent(String(id)) + endpoint; }
}

export function errorText(error: unknown): string {
  if (!(error instanceof HttpErrorResponse)) return 'Something went wrong. Try again.';
  if (error.status === 0 || error.status >= 500) return 'The workbench is temporarily unavailable. Try again.';
  const validation = Object.values(error.error?.errors ?? {}) as string[][];
  return validation.flat()[0] || error.error?.title || 'The request could not be completed.';
}

export function load<T>(request: Observable<T>): Observable<Remote<T>> {
  return request.pipe(
    map(data => ({ state: 'ready', data }) as const),
    catchError(error => of({ state: 'error', message: errorText(error) } as const)),
    startWith({ state: 'loading' } as const)
  );
}

import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { ArrowDownToLine, ArrowRight, CarFront, Clock3, FilePlus, FileText, House, LucideAngularModule, Send, Wallet, X } from 'lucide-angular';
import { firstValueFrom, forkJoin, switchMap } from 'rxjs';
import { ClaimsApi, Details, errorText, load, Status } from './api';
import { currency, StatusChip, statusLabel } from './ui';

type Tab = 'Overview' | 'Activity' | 'Documents' | 'Repairer';

@Component({
  selector: 'claim-detail',
  imports: [DatePipe, ReactiveFormsModule, LucideAngularModule, StatusChip],
  templateUrl: './claim-detail.html'
})
export class ClaimDetail {
  private readonly api = inject(ClaimsApi);
  private readonly dialog = inject(MatDialogRef<ClaimDetail, boolean>);
  private readonly data = inject<{ id: string; number: string }>(MAT_DIALOG_DATA);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly icon = { ArrowDownToLine, ArrowRight, CarFront, Clock3, FilePlus, FileText, House, Send, Wallet, X };
  readonly title = this.data.number;
  readonly format = currency;
  readonly labels = statusLabel;
  readonly tabs: Tab[] = ['Overview', 'Activity', 'Documents', 'Repairer'];
  readonly tab = signal<Tab>('Overview');
  readonly editor = signal<'status' | 'payment' | null>(null);
  readonly busy = signal(false);
  readonly notice = signal('');
  readonly error = signal('');
  private readonly revision = signal(0);
  private changed = false;
  private readonly detailRequest = toObservable(this.revision).pipe(switchMap(() => load(forkJoin({
    detail: this.api.details(this.data.id), events: this.api.history(this.data.id),
    documents: this.api.documents(this.data.id), messages: this.api.messages(this.data.id)
  }))));
  readonly result = toSignal(this.detailRequest, { initialValue: { state: 'loading' } as const });
  readonly statusForm = this.fb.group({
    status: this.fb.control<Status | ''>('', Validators.required),
    remarks: ['', Validators.maxLength(1000)], approvedAmount: this.fb.control<number | null>(null)
  });
  readonly paymentForm = this.fb.group({
    amount: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
    reference: ['', Validators.maxLength(120)]
  });
  readonly messageForm = this.fb.group({
    subject: ['', [Validators.required, Validators.maxLength(120)]], body: ['', [Validators.required, Validators.maxLength(2000)]]
  });
  readonly nextStatus = toSignal(this.statusForm.controls.status.valueChanges, { initialValue: '' });
  readonly needsDecision = computed(() => this.nextStatus() === 'Approved' || this.nextStatus() === 'Declined');

  select(tab: Tab) {
    this.tab.set(tab);
    this.editor.set(null);
    this.error.set('');
    this.notice.set('');
  }
  changeEditor(editor: 'status' | 'payment', details: Details) {
    this.error.set('');
    this.notice.set('');
    this.editor.set(editor);
    this.statusForm.reset({ status: '', remarks: '', approvedAmount: Math.min(details.claim.claimedAmount, details.policy.coverageLimit) });
    this.paymentForm.reset({ amount: details.claim.outstanding, reference: '' });
  }
  cancelEditor() { this.editor.set(null); this.error.set(''); }
  close() { this.dialog.close(this.changed); }
  reload() { this.revision.update(value => value + 1); }
  documentUrl(id: number) { return this.api.downloadUrl(this.data.id, id); }
  size(bytes: number) { return bytes < 1024 ? bytes + ' B' : (bytes / 1024).toFixed(0) + ' KB'; }

  saveStatus(details: Details) {
    const values = this.statusForm.getRawValue();
    if (this.statusForm.invalid || !values.status || (this.needsDecision() && !values.remarks.trim())) {
      this.error.set('Select a status and complete any required decision note.');
      return;
    }
    void this.mutate(() => firstValueFrom(this.api.status(this.data.id, {
      status: values.status as Status, rowVersion: details.rowVersion, remarks: values.remarks,
      approvedAmount: values.status === 'Approved' ? values.approvedAmount : null
    })), 'Status updated.', true);
  }
  savePayment(details: Details) {
    const { amount, reference } = this.paymentForm.getRawValue();
    if (this.paymentForm.invalid || amount === null) { this.error.set('Enter a valid payment amount.'); return; }
    void this.mutate(() => firstValueFrom(this.api.payment(this.data.id, details.rowVersion, amount, reference)), 'Payment recorded.', true);
  }
  upload(input: HTMLInputElement) {
    const file = input.files?.item(0);
    input.value = '';
    if (!file) return;
    if (file.size === 0 || file.size > 5 * 1024 * 1024) { this.error.set('Select a non-empty document up to 5 MB.'); return; }
    void this.mutate(() => firstValueFrom(this.api.upload(this.data.id, file)), 'Document attached.');
  }
  queue() {
    const { subject, body } = this.messageForm.getRawValue();
    if (!subject.trim() || !body.trim() || this.messageForm.invalid) { this.error.set('Enter a subject and a message.'); return; }
    void this.mutate(async () => {
      await firstValueFrom(this.api.message(this.data.id, subject, body));
      this.messageForm.reset();
    }, 'Message queued locally.');
  }
  private async mutate(operation: () => Promise<unknown>, success: string, closeEditor = false) {
    if (this.busy()) return;
    this.busy.set(true);
    this.dialog.disableClose = true;
    this.error.set('');
    this.notice.set('');
    try {
      await operation();
      this.changed = true;
      if (closeEditor) this.editor.set(null);
      this.notice.set(success);
      this.reload();
    } catch (error) {
      this.error.set(errorText(error));
      if (error instanceof HttpErrorResponse && error.status === 409) {
        this.editor.set(null);
        this.changed = true;
        this.reload();
      }
    } finally {
      this.busy.set(false);
      this.dialog.disableClose = false;
    }
  }
}

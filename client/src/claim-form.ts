import { Component, computed, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatDialogRef } from '@angular/material/dialog';
import { LucideAngularModule, X } from 'lucide-angular';
import { firstValueFrom } from 'rxjs';
import { ClaimsApi, errorText, load, Priority, Row } from './api';

@Component({
  selector: 'claim-form',
  imports: [ReactiveFormsModule, LucideAngularModule],
  templateUrl: './claim-form.html'
})
export class ClaimForm {
  private readonly api = inject(ClaimsApi);
  private readonly fb = inject(FormBuilder).nonNullable;
  readonly dialog = inject(MatDialogRef<ClaimForm, Row>);
  readonly closeIcon = X;
  readonly busy = signal(false);
  readonly error = signal('');
  readonly policies = signal<import('./api').Remote<import('./api').Policy[]>>({ state: 'loading' });
  readonly form = this.fb.group({
    policyId: [0, [Validators.required, Validators.min(1)]],
    title: ['', [Validators.required, Validators.maxLength(120)]],
    description: ['', [Validators.required, Validators.maxLength(2500)]],
    incidentDate: ['', Validators.required],
    claimedAmount: this.fb.control<number | null>(null, [Validators.required, Validators.min(0.01)]),
    priority: this.fb.control<Priority>('Normal'), repairer: ['', Validators.maxLength(120)]
  });
  private readonly policyId = toSignal(this.form.controls.policyId.valueChanges, { initialValue: 0 });
  readonly selectedPolicy = computed(() => {
    const choices = this.policies();
    return choices.state === 'ready' ? choices.data.find(policy => policy.id === this.policyId()) : undefined;
  });
  readonly maxDate = computed(() => {
    const today = new Date().toISOString().slice(0, 10);
    const expiry = this.selectedPolicy()?.expiryDate;
    return expiry && expiry < today ? expiry : today;
  });

  constructor() { this.reloadPolicies(); }
  reloadPolicies() { load(this.api.policies()).subscribe(state => this.policies.set(state)); }
  async submit() {
    if (this.busy()) return;
    const values = this.form.getRawValue();
    if (this.form.invalid || values.claimedAmount === null || !values.title.trim() || !values.description.trim()) {
      this.error.set('Complete the required fields.');
      return;
    }
    this.busy.set(true);
    this.dialog.disableClose = true;
    this.error.set('');
    try {
      const created = await firstValueFrom(this.api.create({ ...values, claimedAmount: values.claimedAmount }));
      this.dialog.close(created.claim);
    } catch (error) {
      this.error.set(errorText(error));
    } finally {
      this.busy.set(false);
      this.dialog.disableClose = false;
    }
  }
}

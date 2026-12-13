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
  template: `
    <div class="create-modal">
      <header class="drawer-header">
        <div><h2 tabindex="-1">New claim</h2><p>Register an incident against an existing policy.</p></div>
        <button type="button" class="icon-button" aria-label="Close new claim" [disabled]="busy()" (click)="dialog.close()"><lucide-icon [img]="closeIcon" [size]="22"></lucide-icon></button>
      </header>
      <form [formGroup]="form" (ngSubmit)="submit()" class="create-form" [attr.aria-busy]="busy()">
        @if (error()) { <div class="notice error" role="alert">{{ error() }}</div> }
        <label>Policy and claimant<select formControlName="policyId" required>
          <option [ngValue]="0">Select a policy</option>
          @if (policies(); as choices) {
            @if (choices.state === 'ready') {
              @for (policy of choices.data; track policy.id) {
                <option [ngValue]="policy.id">{{ policy.number }} · {{ policy.claimant }} · {{ policy.type }}</option>
              }
            } @else if (choices.state === 'loading') { <option disabled>Loading policies…</option> }
          }
        </select></label>
        @if (policies(); as choices) { @if (choices.state === 'error') {
          <div class="notice error" role="alert">{{ choices.message }} <button class="text-button" type="button" (click)="reloadPolicies()">Retry policies</button></div>
        } }
        <label>Incident title<input formControlName="title" maxlength="120" required></label>
        <div class="form-columns">
          <label>Incident date<input formControlName="incidentDate" type="date" [attr.min]="selectedPolicy()?.effectiveDate || null" [attr.max]="maxDate()" required></label>
          <label>Claimed amount {{ selectedPolicy() ? '(' + selectedPolicy()?.currency + ')' : '' }}
            <input formControlName="claimedAmount" type="number" min="0.01" step="0.01" required></label>
        </div>
        <label>Description<textarea formControlName="description" rows="3" maxlength="2500" required></textarea></label>
        <div class="form-columns">
          <label>Priority<select formControlName="priority"><option value="Normal">Normal</option><option value="High">High</option></select></label>
          <label>Repairer (optional)<input formControlName="repairer" maxlength="120"></label>
        </div>
        <div class="form-actions"><button class="secondary" type="button" [disabled]="busy()" (click)="dialog.close()">Cancel</button>
          <button class="primary" type="submit" [disabled]="busy()">{{ busy() ? 'Creating…' : 'Create claim' }}</button></div>
      </form>
    </div>
  `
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

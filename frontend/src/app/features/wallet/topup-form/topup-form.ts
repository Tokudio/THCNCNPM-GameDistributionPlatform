import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { WalletStatus } from '../../../core/models/wallet.models';
import { WalletStore } from '../../../core/services/wallet-store';
import { amountError, money } from '../wallet-presentation';
import { WalletFeedback } from '../wallet-feedback/wallet-feedback';

@Component({
  imports: [ReactiveFormsModule, RouterLink, WalletFeedback],
  templateUrl: './topup-form.html',
  styleUrl: './topup-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopupForm {
  private readonly auth = inject(AuthService);
  protected readonly wallet = inject(WalletStore);
  protected readonly summary = this.wallet.summary();
  protected readonly amount = new FormControl('', { nonNullable: true });
  protected readonly form = new FormGroup({ amount: this.amount });
  private readonly value = toSignal(this.amount.valueChanges, { initialValue: '' });
  protected readonly showError = signal(false);
  protected readonly error = computed(() => amountError(this.value()));
  protected readonly frozen = computed(() => this.summary.state().value?.status === WalletStatus.Frozen);
  protected readonly formatted = computed(() => this.error() ? null : money(this.value()));
  protected readonly completed = computed(() => {
    const action = this.wallet.action();
    return action?.kind === 'create-topup' && action.phase === 'confirmed';
  });

  constructor() {
    effect(() => {
      this.auth.verifiedSessionScope();
      this.amount.reset();
      this.showError.set(false);
    });
  }

  protected submit(): void {
    this.showError.set(true);
    if (!this.summary.state().value || this.frozen() || this.wallet.locked() || this.completed() || amountError(this.amount.value)) return;
    this.wallet.create({ amount: this.amount.value, currency: 'VND' });
  }

  protected next(): void {
    this.wallet.dismiss();
    this.amount.reset();
    this.showError.set(false);
  }
}

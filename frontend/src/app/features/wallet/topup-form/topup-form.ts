import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { WalletStatus } from '../../../core/models/wallet.models';
import { WalletApiService, walletProblem } from '../../../core/services/wallet-api.service';
import { WalletStore } from '../../../core/services/wallet-store';
import { amountError, money, WALLET_VNPAY_REDIRECT } from '../wallet-presentation';
import { WalletFeedback } from '../wallet-feedback/wallet-feedback';

@Component({
  imports: [ReactiveFormsModule, RouterLink, WalletFeedback],
  templateUrl: './topup-form.html',
  styleUrl: './topup-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopupForm {
  private readonly auth = inject(AuthService);
  private readonly api = inject(WalletApiService);
  private readonly redirect = inject(WALLET_VNPAY_REDIRECT);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly wallet = inject(WalletStore);
  protected readonly summary = this.wallet.summary();
  protected readonly mode = signal<'manual' | 'vnpay'>('manual');
  protected readonly vnPayAvailable = computed(() => this.summary.state().value?.vnPayTopupAvailable === true);
  protected readonly vnPayPresets = ['50000', '100000', '200000', '500000'] as const;
  protected readonly money = money;
  protected readonly vnPaySubmitting = signal(false);
  protected readonly vnPayApiError = signal<string | null>(null);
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
      this.mode.set('manual');
      this.amount.reset();
      this.showError.set(false);
      this.vnPayApiError.set(null);
    });
  }

  protected selectMode(next: 'manual' | 'vnpay'): void {
    if (this.wallet.locked() || this.vnPaySubmitting()) return;
    if (next === 'vnpay' && !this.vnPayAvailable()) return;
    this.mode.set(next);
    this.showError.set(false);
    this.vnPayApiError.set(null);
  }

  protected selectPreset(preset: string): void {
    if (this.wallet.locked() || this.vnPaySubmitting()) return;
    this.amount.setValue(preset);
    this.showError.set(false);
    this.vnPayApiError.set(null);
  }

  protected submit(): void {
    this.showError.set(true);
    this.vnPayApiError.set(null);
    if (!this.summary.state().value || this.frozen() || this.wallet.locked() || this.vnPaySubmitting() || this.completed() || amountError(this.amount.value)) return;
    if (this.mode() === 'vnpay' && this.vnPayAvailable()) {
      this.vnPaySubmitting.set(true);
      this.api.createVnPayTopup({ amount: this.amount.value.trim(), currency: 'VND' }).pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.vnPaySubmitting.set(false)),
      ).subscribe({
        next: response => this.redirect(response.paymentUrl),
        error: (err: unknown) => this.vnPayApiError.set(walletProblem(err).message),
      });
      return;
    }
    this.wallet.create({ amount: this.amount.value, currency: 'VND' });
  }

  protected next(): void {
    this.wallet.dismiss();
    this.amount.reset();
    this.showError.set(false);
    this.vnPayApiError.set(null);
  }
}

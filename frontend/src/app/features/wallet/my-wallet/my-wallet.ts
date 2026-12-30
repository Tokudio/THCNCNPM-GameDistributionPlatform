import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { WalletStatus, WalletTopupStatus, WalletTransactionType } from '../../../core/models/wallet.models';
import { WalletApiService, walletProblem } from '../../../core/services/wallet-api.service';
import { WalletStore } from '../../../core/services/wallet-store';
import {
  amountError, money, statusTone, topupChannelLabel, topupFilter, topupFilters, topupStatusFor,
  transactionLabel, WALLET_VNPAY_REDIRECT, walletStatus, walletTime,
} from '../wallet-presentation';
import { WalletFeedback } from '../wallet-feedback/wallet-feedback';

@Component({
  imports: [ReactiveFormsModule, RouterLink, WalletFeedback],
  templateUrl: './my-wallet.html',
  styleUrl: './my-wallet.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyWallet {
  private readonly auth = inject(AuthService);
  private readonly api = inject(WalletApiService);
  private readonly redirect = inject(WALLET_VNPAY_REDIRECT);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly wallet = inject(WalletStore);
  protected readonly summary = this.wallet.summary();
  protected readonly demo = computed(() => this.summary.state().value?.demoInstantTopupAvailable === true);
  protected readonly vnPayAvailable = computed(() => this.summary.state().value?.vnPayTopupAvailable === true);
  protected readonly demoAmount = new FormControl('', { nonNullable: true });
  protected readonly demoForm = new FormGroup({ amount: this.demoAmount });
  protected readonly demoError = signal<string | null>(null);
  protected readonly vnPayOpen = signal(false);
  protected readonly vnPayAmount = new FormControl('', { nonNullable: true });
  protected readonly vnPayForm = new FormGroup({ amount: this.vnPayAmount });
  private readonly vnPayValue = toSignal(this.vnPayAmount.valueChanges, { initialValue: '' });
  protected readonly vnPayFieldError = signal<string | null>(null);
  protected readonly vnPayApiError = signal<string | null>(null);
  protected readonly vnPaySubmitting = signal(false);
  protected readonly vnPayPreview = computed(() => {
    const val = this.vnPayValue();
    return !val || amountError(val) ? null : money(val);
  });
  protected readonly vnPayPresets = ['50000', '100000', '200000', '500000'] as const;
  protected readonly filter = signal<WalletTopupStatus | null>(null);
  private readonly showHistory = computed(() => !!this.summary.state().value && !this.demo());
  protected readonly transactions = this.wallet.transactions(this.showHistory);
  protected readonly topups = this.wallet.topups(this.filter, this.showHistory);
  protected readonly filters = topupFilters;
  protected readonly frozen = WalletStatus.Frozen;
  protected readonly txType = WalletTransactionType;
  protected readonly money = money;
  protected readonly date = walletTime;
  protected readonly label = topupStatusFor;
  protected readonly channelLabel = topupChannelLabel;
  protected readonly tone = statusTone;
  protected readonly walletLabel = walletStatus;
  protected readonly transaction = transactionLabel;

  constructor() {
    effect(() => {
      this.auth.verifiedSessionScope();
      this.demoAmount.reset();
      this.demoError.set(null);
      this.vnPayOpen.set(false);
      this.vnPayAmount.reset();
      this.vnPayFieldError.set(null);
      this.vnPayApiError.set(null);
    });
    effect(() => {
      const action = this.wallet.action();
      if (action?.kind === 'demo-topup' && action.phase === 'confirmed') {
        this.demoAmount.reset();
        this.demoError.set(null);
      }
    });
  }

  protected submitDemo(): void {
    if (!this.demo() || this.wallet.locked() || this.summary.state().value?.status === this.frozen) return;
    const amount = this.demoAmount.value;
    const error = amountError(amount);
    this.demoError.set(error);
    if (!error) this.wallet.createDemo({ amount, currency: 'VND' });
  }

  protected toggleVnPay(): void {
    if (!this.vnPayAvailable() || this.summary.state().value?.status === this.frozen) return;
    this.vnPayOpen.update(open => !open);
    this.vnPayFieldError.set(null);
    this.vnPayApiError.set(null);
  }

  protected selectPreset(amount: string): void {
    if (this.vnPaySubmitting()) return;
    this.vnPayAmount.setValue(amount);
    this.vnPayFieldError.set(null);
    this.vnPayApiError.set(null);
  }

  protected submitVnPay(): void {
    if (!this.vnPayAvailable() || this.vnPaySubmitting() || this.summary.state().value?.status === this.frozen) return;
    const amount = this.vnPayAmount.value.trim();
    const error = amountError(amount);
    this.vnPayFieldError.set(error);
    this.vnPayApiError.set(null);
    if (error) return;

    this.vnPaySubmitting.set(true);
    this.api.createVnPayTopup({ amount, currency: 'VND' }).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.vnPaySubmitting.set(false)),
    ).subscribe({
      next: response => this.redirect(response.paymentUrl),
      error: (err: unknown) => this.vnPayApiError.set(walletProblem(err).message),
    });
  }

  protected changeFilter(value: string): void {
    this.filter.set(topupFilter(value));
  }
}

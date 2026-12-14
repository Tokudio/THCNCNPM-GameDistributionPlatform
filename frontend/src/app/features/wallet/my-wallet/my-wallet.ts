import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { WalletStatus, WalletTopupStatus } from '../../../core/models/wallet.models';
import { WalletStore } from '../../../core/services/wallet-store';
import { amountError, money, statusTone, topupFilter, topupFilters, topupStatus, transactionLabel, walletStatus, walletTime } from '../wallet-presentation';
import { WalletFeedback } from '../wallet-feedback/wallet-feedback';

@Component({
  imports: [ReactiveFormsModule, RouterLink, WalletFeedback],
  templateUrl: './my-wallet.html',
  styleUrl: './my-wallet.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyWallet {
  private readonly auth = inject(AuthService);
  protected readonly wallet = inject(WalletStore);
  protected readonly summary = this.wallet.summary();
  protected readonly demo = computed(() => this.summary.state().value?.demoInstantTopupAvailable === true);
  protected readonly demoAmount = new FormControl('', { nonNullable: true });
  protected readonly demoForm = new FormGroup({ amount: this.demoAmount });
  protected readonly demoError = signal<string | null>(null);
  protected readonly filter = signal<WalletTopupStatus | null>(null);
  private readonly showHistory = computed(() => !!this.summary.state().value && !this.demo());
  protected readonly transactions = this.wallet.transactions(this.showHistory);
  protected readonly topups = this.wallet.topups(this.filter, this.showHistory);
  protected readonly filters = topupFilters;
  protected readonly frozen = WalletStatus.Frozen;
  protected readonly money = money;
  protected readonly date = walletTime;
  protected readonly label = topupStatus;
  protected readonly tone = statusTone;
  protected readonly walletLabel = walletStatus;
  protected readonly transaction = transactionLabel;

  constructor() {
    effect(() => {
      this.auth.verifiedSessionScope();
      this.demoAmount.reset();
      this.demoError.set(null);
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

  protected changeFilter(value: string): void {
    this.filter.set(topupFilter(value));
  }
}

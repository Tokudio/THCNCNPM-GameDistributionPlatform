import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { WalletTopupStatus } from '../../../core/models/wallet.models';
import { WalletStore } from '../../../core/services/wallet-store';
import { WalletFeedback } from '../../wallet/wallet-feedback/wallet-feedback';
import { money, statusTone, topupFilter, topupFilters, topupStatus, walletTime } from '../../wallet/wallet-presentation';

@Component({
  imports: [RouterLink, WalletFeedback],
  templateUrl: './admin-wallet-topups.html',
  styleUrl: './admin-wallet-topups.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminWalletTopups {
  protected readonly wallet = inject(WalletStore);
  protected readonly filter = signal<WalletTopupStatus | null>(null);
  protected readonly page = this.wallet.adminTopups(this.filter);
  protected readonly filters = topupFilters;
  protected readonly money = money;
  protected readonly date = walletTime;
  protected readonly label = topupStatus;
  protected readonly tone = statusTone;

  protected changeFilter(value: string): void {
    this.filter.set(topupFilter(value));
  }
}

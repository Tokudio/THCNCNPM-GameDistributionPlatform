import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { WalletStore } from '../../../core/services/wallet-store';

@Component({
  selector: 'app-wallet-feedback',
  imports: [RouterLink],
  templateUrl: './wallet-feedback.html',
  styleUrl: './wallet-feedback.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WalletFeedback {
  protected readonly wallet = inject(WalletStore);
  readonly showConfirmed = input(true);
}

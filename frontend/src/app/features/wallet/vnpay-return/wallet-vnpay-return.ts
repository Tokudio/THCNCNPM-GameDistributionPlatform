import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { VnPayTopupStatus, WalletVnPayConfirmResponse } from '../../../core/models/wallet.models';
import { NotificationStore } from '../../../core/services/notification-store';
import { WalletApiService } from '../../../core/services/wallet-api.service';
import { WalletBalanceStore } from '../../../core/services/wallet-balance-store';
import { WalletStore } from '../../../core/services/wallet-store';
import { money } from '../wallet-presentation';

type ReturnState =
  | { kind: 'loading' }
  | { kind: 'done'; result: WalletVnPayConfirmResponse }
  | { kind: 'error'; message: string };

@Component({
  imports: [RouterLink],
  templateUrl: './wallet-vnpay-return.html',
  styleUrl: './wallet-vnpay-return.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WalletVnPayReturn {
  private readonly route = inject(ActivatedRoute);
  private readonly walletApi = inject(WalletApiService);
  private readonly walletStore = inject(WalletStore);
  private readonly walletBalance = inject(WalletBalanceStore);
  private readonly notifications = inject(NotificationStore);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly state = signal<ReturnState>({ kind: 'loading' });
  protected readonly topupStatus = VnPayTopupStatus;
  protected readonly money = money;

  constructor() {
    this.verify();
  }

  protected retry(): void {
    this.verify();
  }

  private verify(): void {
    const paramMap = this.route.snapshot.queryParamMap;
    const params: Record<string, string> = {};
    for (const key of paramMap.keys) {
      const value = paramMap.get(key);
      if (key.startsWith('vnp_') && value !== null && value !== '') {
        params[key] = value;
      }
    }

    if (!params['vnp_TxnRef'] || !params['vnp_SecureHash']) {
      this.state.set({
        kind: 'error',
        message: 'Thiếu tham số xác thực từ VNPay. Vui lòng kiểm tra lại lịch sử ví của bạn.',
      });
      return;
    }

    this.state.set({ kind: 'loading' });
    this.walletApi.confirmVnPayTopupReturn(params).pipe(
      takeUntilDestroyed(this.destroyRef),
    ).subscribe({
      next: result => {
        this.state.set({ kind: 'done', result });
        this.walletStore.refresh();
        if (result.status === VnPayTopupStatus.Credited) {
          this.walletBalance.refresh();
          this.notifications.refreshUnread();
        }
      },
      error: (error: unknown) => this.state.set({ kind: 'error', message: this.extractError(error) }),
    });
  }

  private extractError(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      const detail = typeof error.error?.detail === 'string' ? error.error.detail : null;
      if (detail) return detail;
      if (error.status === 0) return 'Không thể kết nối máy chủ để xác thực giao dịch nạp ví VNPay.';
      if (error.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    }
    return 'Không thể xác thực giao dịch nạp ví VNPay. Vui lòng kiểm tra lại Ví của tôi.';
  }
}


import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { OrderStatus, PaymentStatus, VnPayConfirmResult } from '../../../core/models/order.models';
import { OrderService } from '../../../core/services/order.service';
import { formatMoney } from '../../store/store-presentation';

type ReturnState =
  | { kind: 'loading' }
  | { kind: 'done'; result: VnPayConfirmResult }
  | { kind: 'error'; message: string };

@Component({
  imports: [RouterLink],
  templateUrl: './vnpay-return.html',
  styleUrl: './vnpay-return.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VnPayReturn {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly orders = inject(OrderService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly state = signal<ReturnState>({ kind: 'loading' });
  protected readonly orderStatus = OrderStatus;
  protected readonly paymentStatus = PaymentStatus;
  protected readonly money = formatMoney;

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
        message: 'Thiếu tham số xác thực từ VNPay. Vui lòng kiểm tra lại đơn hàng của bạn.',
      });
      return;
    }

    if (params['vnp_TxnRef'].toUpperCase().startsWith('WTP-')) {
      void this.router.navigate(['/wallet/vnpay-return'], { queryParams: params, replaceUrl: true });
      return;
    }

    this.state.set({ kind: 'loading' });
    this.orders.confirmVnPayReturn(params).pipe(
      takeUntilDestroyed(this.destroyRef),
    ).subscribe({
      next: result => this.state.set({ kind: 'done', result }),
      error: (error: unknown) => this.state.set({ kind: 'error', message: this.extractError(error) }),
    });
  }

  private extractError(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      const detail = typeof error.error?.detail === 'string' ? error.error.detail : null;
      if (detail) return detail;
      if (error.status === 0) return 'Không thể kết nối máy chủ để xác thực kết quả VNPay.';
      if (error.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    }
    return 'Không thể xác thực giao dịch VNPay. Vui lòng kiểm tra trạng thái đơn hàng.';
  }
}


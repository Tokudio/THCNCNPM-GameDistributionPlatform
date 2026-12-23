import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, combineLatest, distinctUntilChanged, map, of, startWith, Subject, switchMap, tap } from 'rxjs';
import { Page } from '../../../core/models/game-store.models';
import { OrderStatus, OrderSummary, PaymentMethod } from '../../../core/models/order.models';
import { OrderService } from '../../../core/services/order.service';
import { OwnedGamesStore } from '../../../core/services/owned-games-store';
import { RefundService } from '../../../core/services/refund.service';
import { WalletBalanceStore } from '../../../core/services/wallet-balance-store';
import { GameArtwork } from '../../store/components/game-artwork/game-artwork';
import { formatMoney, minorUnits, storeError } from '../../store/store-presentation';

type OrderHistoryQuery = { status: OrderStatus | null; page: number };
type OrderHistoryState =
  | { kind: 'loading'; query: OrderHistoryQuery }
  | { kind: 'ready'; data: Page<OrderSummary>; query: OrderHistoryQuery }
  | { kind: 'error'; message: string; query: OrderHistoryQuery };

const PAGE_SIZE = 10;

function parseStatus(raw: string | null): OrderStatus | null {
  if (raw === null || raw === '') return null;
  const normalized = raw.trim().toLowerCase();
  if (normalized === '0' || normalized === 'pending') return OrderStatus.Pending;
  if (normalized === '1' || normalized === 'paid' || normalized === 'completed') return OrderStatus.Paid;
  if (normalized === '2' || normalized === 'cancelled' || normalized === 'failed') return OrderStatus.Cancelled;
  if (normalized === '3' || normalized === 'refunded') return OrderStatus.Refunded;
  return null;
}

@Component({
  imports: [DatePipe, RouterLink, GameArtwork],
  templateUrl: './order-history.html',
  styleUrl: './order-history.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderHistory {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly orders = inject(OrderService);
  private readonly refunds = inject(RefundService);
  private readonly walletBalance = inject(WalletBalanceStore);
  private readonly ownedGames = inject(OwnedGamesStore);
  private readonly refresh = new Subject<void>();

  protected readonly status = OrderStatus;
  protected readonly money = formatMoney;
  protected readonly minorUnits = minorUnits;
  protected readonly filters: ReadonlyArray<{ label: string; value: OrderStatus | null }> = [
    { label: 'Tất cả', value: null },
    { label: 'Thành công', value: OrderStatus.Paid },
    { label: 'Chờ thanh toán', value: OrderStatus.Pending },
    { label: 'Đã hoàn tiền', value: OrderStatus.Refunded },
    { label: 'Thất bại', value: OrderStatus.Cancelled },
  ];

  protected readonly refundTarget = signal<OrderSummary | null>(null);
  protected readonly refundReason = signal('');
  protected readonly refundSubmitting = signal(false);
  protected readonly refundError = signal<string | null>(null);
  protected readonly banner = signal<string | null>(null);

  private readonly query = this.route.queryParamMap.pipe(
    map(params => {
      const page = Number(params.get('page'));
      return {
        status: parseStatus(params.get('status')),
        page: Number.isInteger(page) && page >= 1 && page <= 1_000_000 ? page : 1,
      };
    }),
    distinctUntilChanged((a, b) => a.status === b.status && a.page === b.page),
  );

  protected readonly state = toSignal(
    combineLatest([this.query, this.refresh.pipe(startWith(undefined))]).pipe(
      switchMap(([query]) =>
        this.orders.listMine(query.page, PAGE_SIZE, query.status).pipe(
          tap(data => {
            if (data.items.some(item => item.status === OrderStatus.Refunded)) {
              this.walletBalance.refresh();
              this.ownedGames.refreshIfLoaded();
            }
          }),
          map(data => ({ kind: 'ready', data, query }) as const),
          catchError(error => of<OrderHistoryState>({ kind: 'error', message: storeError(error), query })),
          startWith<OrderHistoryState>({ kind: 'loading', query }),
        ),
      ),
    ),
    { requireSync: true },
  );

  protected selectStatus(status: OrderStatus | null): void {
    this.goTo(1, status);
  }

  protected changePage(page: number, currentStatus: OrderStatus | null): void {
    if (page >= 1) this.goTo(page, currentStatus);
  }

  protected retry(): void {
    this.refresh.next();
  }

  protected openRefundModal(order: OrderSummary): void {
    this.refundTarget.set(order);
    this.refundReason.set('');
    this.refundError.set(null);
    this.banner.set(null);
  }

  protected closeRefundModal(): void {
    if (this.refundSubmitting()) return;
    this.refundTarget.set(null);
    this.refundReason.set('');
    this.refundError.set(null);
  }

  protected updateRefundReason(value: string): void {
    this.refundReason.set(value);
    if (this.refundError()) this.refundError.set(null);
  }

  protected submitRefund(): void {
    const target = this.refundTarget();
    if (!target || this.refundSubmitting()) return;

    const trimmed = this.refundReason().trim();
    if (trimmed.length < 10) {
      this.refundError.set('Vui lòng nhập lý do hoàn tiền ít nhất 10 ký tự.');
      return;
    }
    if (trimmed.length > 500) {
      this.refundError.set('Lý do hoàn tiền không được vượt quá 500 ký tự.');
      return;
    }

    this.refundSubmitting.set(true);
    this.refundError.set(null);
    this.refunds.createForOrder(target.id, trimmed).subscribe({
      next: () => {
        this.refundSubmitting.set(false);
        this.refundTarget.set(null);
        this.refundReason.set('');
        this.banner.set(`Đã gửi yêu cầu hoàn tiền cho đơn ${target.orderCode}. Quản trị viên sẽ xem xét trong thời gian sớm nhất.`);
        this.refresh.next();
      },
      error: error => {
        this.refundSubmitting.set(false);
        this.refundError.set(storeError(error));
      },
    });
  }

  protected statusLabel(status: OrderStatus): string {
    switch (status) {
      case OrderStatus.Paid:
        return 'Thành công';
      case OrderStatus.Pending:
        return 'Chờ thanh toán';
      case OrderStatus.Refunded:
        return 'Đã hoàn tiền';
      case OrderStatus.Cancelled:
        return 'Thất bại';
    }
  }

  protected statusTone(status: OrderStatus): string {
    switch (status) {
      case OrderStatus.Paid:
        return 'success';
      case OrderStatus.Pending:
        return 'pending';
      case OrderStatus.Refunded:
        return 'refunded';
      case OrderStatus.Cancelled:
        return 'failed';
    }
  }

  protected hasDiscount(order: OrderSummary): boolean {
    return minorUnits(order.discountAmount) > 0n;
  }

  protected paymentMethodLabel(order: OrderSummary): string {
    switch (order.paymentMethod) {
      case PaymentMethod.VnPay:
        return 'VNPay';
      case PaymentMethod.Wallet:
        return 'Ví của tôi';
      case PaymentMethod.Mock:
        return 'Thanh toán mô phỏng';
      default:
        return (order.status === OrderStatus.Paid || order.status === OrderStatus.Refunded) && minorUnits(order.totalAmount) === 0n
          ? 'Nhận miễn phí'
          : 'Chưa thanh toán';
    }
  }

  private goTo(page: number, status: OrderStatus | null): void {
    void this.router.navigate([], {
      relativeTo: this.route,
      queryParams: {
        status: status === null ? null : String(status),
        page: page > 1 ? page : null,
      },
    });
  }
}

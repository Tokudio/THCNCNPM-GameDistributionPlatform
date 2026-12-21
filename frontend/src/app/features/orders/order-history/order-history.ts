import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, combineLatest, distinctUntilChanged, map, of, startWith, Subject, switchMap } from 'rxjs';
import { Page } from '../../../core/models/game-store.models';
import { OrderStatus, OrderSummary, PaymentMethod } from '../../../core/models/order.models';
import { OrderService } from '../../../core/services/order.service';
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
  private readonly refresh = new Subject<void>();

  protected readonly status = OrderStatus;
  protected readonly money = formatMoney;
  protected readonly minorUnits = minorUnits;
  protected readonly filters: ReadonlyArray<{ label: string; value: OrderStatus | null }> = [
    { label: 'Tất cả', value: null },
    { label: 'Thành công', value: OrderStatus.Paid },
    { label: 'Chờ thanh toán', value: OrderStatus.Pending },
    { label: 'Thất bại', value: OrderStatus.Cancelled },
  ];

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

  protected statusLabel(status: OrderStatus): string {
    switch (status) {
      case OrderStatus.Paid:
        return 'Thành công';
      case OrderStatus.Pending:
        return 'Chờ thanh toán';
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
        return order.status === OrderStatus.Paid && minorUnits(order.totalAmount) === 0n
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

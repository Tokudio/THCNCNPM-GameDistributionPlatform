import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { catchError, combineLatest, distinctUntilChanged, map, of, startWith, Subject, switchMap } from 'rxjs';
import { Order } from '../../core/models/order.models';
import { AuthService } from '../../core/auth/auth.service';
import { OrderService } from '../../core/services/order.service';

type OrderState = { kind: 'loading' } | { kind: 'ready'; order: Order } | { kind: 'error'; message: string };

function mapConflictMessage(detail: unknown): string {
  if (typeof detail !== 'string' || !detail.trim()) {
    return 'Trạng thái đơn hàng đã thay đổi. Vui lòng tải lại để kiểm tra.';
  }
  const normalized = detail.trim();
  if (normalized.includes('cannot accept a new mock payment')) {
    return 'Đơn hàng này không thể thực hiện thanh toán mô phỏng mới. Vui lòng kiểm tra trạng thái đơn hàng.';
  }
  if (normalized.includes('already paid')) {
    return 'Đơn hàng này đã được thanh toán trước đó.';
  }
  if (normalized.includes('was cancelled')) {
    return 'Đơn hàng này đã bị hủy. Vui lòng tạo đơn hàng mới.';
  }
  return normalized;
}

export function checkoutError(error: unknown): { message: string; owned: boolean } {
  const fallback = { message: 'Không thể tải hoặc cập nhật đơn hàng. Vui lòng thử lại.', owned: false };
  if (!(error instanceof HttpErrorResponse)) return fallback;
  if (error.error?.name === 'TimeoutError') {
    return { message: 'Yêu cầu quá thời gian chờ. Vui lòng kiểm tra trạng thái đơn hàng trước khi thử lại.', owned: false };
  }
  if (error.status === 0) {
    return { message: 'Không thể kết nối mạng. Nếu bạn đã gửi thanh toán, hãy kiểm tra trạng thái đơn hàng trước khi thử lại.', owned: false };
  }
  if (error.error?.code === 'game_already_owned') return { message: 'Bạn đã sở hữu trò chơi này.', owned: true };
  if (error.error?.code === 'checkout_unavailable') return { message: 'Thanh toán mô phỏng hiện không khả dụng trong môi trường này.', owned: false };
  if (error.status === 401) return { message: 'Vui lòng đăng nhập lại để tiếp tục.', owned: false };
  if (error.status === 403) return { message: 'Bạn không có quyền truy cập đơn hàng này.', owned: false };
  if (error.status === 404) return { message: 'Trò chơi hoặc đơn hàng không tồn tại hoặc không khả dụng.', owned: false };
  if (error.status === 409) return { message: mapConflictMessage(error.error?.detail), owned: false };
  return fallback;
}

export function loadCheckoutOrder() {
  const route = inject(ActivatedRoute);
  const orders = inject(OrderService);
  const session = inject(AuthService).verifiedSessionScope;
  const reload = new Subject<void>();
  const response = toSignal(combineLatest([
    route.paramMap.pipe(map(params => params.get('id') ?? ''), distinctUntilChanged()),
    reload.pipe(startWith(undefined)),
    toObservable(session),
  ]).pipe(
    switchMap(([id, , scope]) => scope ? orders.get(id).pipe(
      map(order => ({ kind: 'ready', order }) as const),
      catchError(error => of<OrderState>({ kind: 'error', message: checkoutError(error).message })),
      startWith<OrderState>({ kind: 'loading' }),
      map(state => ({ scope, state })),
    ) : of(null)),
  ), { initialValue: null });
  const state = computed<OrderState>(() => {
    const result = response();
    return result?.scope === session() ? result.state : { kind: 'loading' };
  });
  return { state, retry: () => reload.next() };
}

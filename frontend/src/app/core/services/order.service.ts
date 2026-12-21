import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject, Injectable, InjectionToken } from '@angular/core';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';
import { Page } from '../models/game-store.models';
import {
  MockPaymentOutcome,
  MockPaymentResult,
  Order,
  OrderStatus,
  OrderSummary,
  VnPayConfirmResult,
  VnPayCreateResult,
} from '../models/order.models';

export const VNPAY_REDIRECT = new InjectionToken<(url: string) => void>('VNPAY_REDIRECT', {
  providedIn: 'root',
  factory: () => (url: string) => window.location.assign(url),
});

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_BASE}/orders`;

  create(gameId: string) {
    return this.http.post<Order>(this.url, { gameId }, this.options());
  }

  get(orderId: string) {
    return this.http.get<Order>(`${this.url}/${encodeURIComponent(orderId)}`, this.options());
  }

  listMine(pageNumber = 1, pageSize = 10, status: OrderStatus | null = null) {
    let params = new HttpParams()
      .set('pageNumber', String(pageNumber))
      .set('pageSize', String(pageSize));
    if (status !== null) {
      params = params.set('status', String(status));
    }
    return this.http.get<Page<OrderSummary>>(`${this.url}/my`, { ...this.options(), params });
  }

  confirm(orderId: string, outcome: MockPaymentOutcome) {
    return this.http.post<MockPaymentResult>(`${this.url}/${encodeURIComponent(orderId)}/mock-payment`,
      { outcome }, this.options());
  }

  createVnPayPayment(orderId: string) {
    return this.http.post<VnPayCreateResult>(
      `${this.url}/${encodeURIComponent(orderId)}/vnpay-payment`,
      null,
      this.options(),
    );
  }

  confirmVnPayReturn(queryParameters: Record<string, string>) {
    return this.http.post<VnPayConfirmResult>(
      `${API_BASE}/payments/vnpay/return`,
      queryParameters,
      this.options(),
    );
  }

  private options() {
    return { context: new HttpContext().set(REQUIRES_AUTH, true), timeout: 15_000 };
  }
}

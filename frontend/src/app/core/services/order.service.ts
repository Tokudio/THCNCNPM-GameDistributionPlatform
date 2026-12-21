import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable, InjectionToken } from '@angular/core';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';
import {
  MockPaymentOutcome,
  MockPaymentResult,
  Order,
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

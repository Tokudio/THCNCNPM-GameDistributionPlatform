import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { Order, OrderStatus, PaymentStatus } from '../../core/models/order.models';
import { VNPAY_REDIRECT } from '../../core/services/order.service';

const orderId = '33333333-3333-4333-8333-333333333333';
const gameId = '44444444-4444-4444-8444-444444444444';
const orderUrl = `/api/v1/orders/${orderId}`;
const createVnPayUrl = `${orderUrl}/vnpay-payment`;
const returnApiUrl = '/api/v1/payments/vnpay/return';

const pendingOrder: Order = {
  id: orderId,
  orderCode: 'ORD-VNPAY-01',
  status: OrderStatus.Pending,
  currency: 'VND',
  createdAt: '2026-12-21T00:00:00Z',
  paidAt: null,
  originalAmount: '250000.00',
  discountAmount: '0.00',
  totalAmount: '250000.00',
  items: [{ gameId, gameTitle: 'VNPay Adventure', coverImageUrl: null, categories: [], unitPrice: '250000.00' }],
  paymentStatus: null,
  paymentMessage: null,
  ownershipGranted: false,
  mockPaymentAvailable: true,
};

describe('VNPay checkout and return flow', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let auth: AuthService;
  let redirectSpy: ReturnType<typeof vi.fn<(url: string) => void>>;

  const view = () => harness.routeNativeElement!;
  const render = () => { TestBed.tick(); harness.detectChanges(); };
  const button = (text: string) => [...view().querySelectorAll('button')].find(item => item.textContent?.trim() === text);

  beforeEach(() => {
    sessionStorage.clear();
    redirectSpy = vi.fn<(url: string) => void>();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: VNPAY_REDIRECT, useValue: redirectSpy },
      ],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  async function login() {
    const done = firstValueFrom(auth.login({ email: 'vnpay@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'vnpay.fixture.signature',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 120_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({
      id: 'user-1',
      displayName: 'VNPay Buyer',
      email: 'vnpay@example.test',
      roles: ['User'],
    });
    await done;
  }

  it('creates a VNPay payment URL on checkout and redirects to VNPay Sandbox', async () => {
    await login();
    harness = await RouterTestingHarness.create(`/checkout/${orderId}/payment`);
    render();
    http.expectOne(orderUrl).flush(pendingOrder);
    render();

    button('VNPay')!.click();
    render();
    expect(view().textContent).toContain('Cổng thanh toán VNPay');

    button('Thanh toán qua VNPay')!.click();
    render();

    const req = http.expectOne({ method: 'POST', url: createVnPayUrl });
    expect(req.request.headers.get('Authorization')).toBe('Bearer vnpay.fixture.signature');
    req.flush({
      orderId,
      paymentId: '55555555-5555-4555-8555-555555555555',
      paymentUrl: 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=25000000&vnp_SecureHash=abc',
      expiresAtUtc: '2026-12-21T00:15:00Z',
    });
    render();

    expect(redirectSpy).toHaveBeenCalledWith(
      'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=25000000&vnp_SecureHash=abc',
    );
  });

  it('forwards all vnp_* query parameters on return and renders success with library link', async () => {
    await login();
    harness = await RouterTestingHarness.create(
      '/checkout/vnpay-return?vnp_TxnRef=0123456789abcdef0123456789abcdef&vnp_Amount=25000000&vnp_ResponseCode=00&vnp_TransactionStatus=00&vnp_TransactionNo=14567890&vnp_SecureHash=deadbeef&ignored=1',
    );
    render();

    const req = http.expectOne({ method: 'POST', url: returnApiUrl });
    expect(req.request.body).toEqual({
      vnp_TxnRef: '0123456789abcdef0123456789abcdef',
      vnp_Amount: '25000000',
      vnp_ResponseCode: '00',
      vnp_TransactionStatus: '00',
      vnp_TransactionNo: '14567890',
      vnp_SecureHash: 'deadbeef',
    });
    req.flush({
      orderId,
      orderCode: 'ORD-VNPAY-01',
      orderStatus: OrderStatus.Paid,
      paymentStatus: PaymentStatus.Succeeded,
      currency: 'VND',
      amount: '250000.00',
      ownershipGranted: true,
      alreadyProcessed: false,
      responseCode: '00',
      transactionNo: '14567890',
      message: 'Thanh toán VNPay thành công.',
    });
    render();

    expect(view().querySelector('h1')?.textContent).toContain('Thanh toán VNPay thành công');
    expect(view().textContent).toContain('ORD-VNPAY-01');
    expect(view().textContent).toContain('14567890');
    expect(view().querySelector('a[href="/library"]')).not.toBeNull();
  });

  it('renders failure state with retry link when VNPay reports a cancelled transaction', async () => {
    await login();
    harness = await RouterTestingHarness.create(
      '/checkout/vnpay-return?vnp_TxnRef=0123456789abcdef0123456789abcdef&vnp_Amount=25000000&vnp_ResponseCode=24&vnp_SecureHash=deadbeef',
    );
    render();

    const req = http.expectOne({ method: 'POST', url: returnApiUrl });
    req.flush({
      orderId,
      orderCode: 'ORD-VNPAY-01',
      orderStatus: OrderStatus.Pending,
      paymentStatus: PaymentStatus.Failed,
      currency: 'VND',
      amount: '250000.00',
      ownershipGranted: false,
      alreadyProcessed: false,
      responseCode: '24',
      transactionNo: null,
      message: 'Khách hàng đã hủy giao dịch thanh toán.',
    });
    render();

    expect(view().querySelector('h1')?.textContent).toContain('Thanh toán VNPay thất bại');
    expect(view().textContent).toContain('Khách hàng đã hủy giao dịch thanh toán.');
    expect(view().querySelector(`a[href="/checkout/${orderId}/payment"]`)).not.toBeNull();
  });

  it('shows a validation error without calling backend when return URL lacks VNPay parameters', async () => {
    await login();
    harness = await RouterTestingHarness.create('/checkout/vnpay-return');
    render();

    http.expectNone(returnApiUrl);
    expect(view().querySelector('[role=alert]')?.textContent).toContain('Thiếu tham số xác thực từ VNPay');
  });
});


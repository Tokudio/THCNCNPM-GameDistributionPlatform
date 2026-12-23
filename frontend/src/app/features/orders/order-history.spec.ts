import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { Page } from '../../core/models/game-store.models';
import { OrderStatus, OrderSummary, PaymentMethod, PaymentStatus } from '../../core/models/order.models';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { StoreHeader } from '../store/components/store-header/store-header';

const myOrdersUrl = '/api/v1/orders/my';
const pendingId = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
const paidId = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
const failedId = 'cccccccc-cccc-4ccc-8ccc-cccccccccccc';
const gameA = '11111111-1111-4111-8111-111111111111';
const gameB = '22222222-2222-4222-8222-222222222222';

const sampleItems: OrderSummary[] = [
  {
    id: pendingId,
    orderCode: 'ORD-PENDING-01',
    status: OrderStatus.Pending,
    currency: 'VND',
    createdAt: '2026-12-21T10:00:00Z',
    paidAt: null,
    originalAmount: '300000.00',
    discountAmount: '60000.00',
    totalAmount: '240000.00',
    paymentStatus: null,
    paymentMethod: null,
    gameId: gameA,
    gameTitle: 'Cyber Tactics',
    coverImageUrl: null,
  },
  {
    id: paidId,
    orderCode: 'ORD-VNPAY-02',
    status: OrderStatus.Paid,
    currency: 'VND',
    createdAt: '2026-12-20T09:00:00Z',
    paidAt: '2026-12-20T09:02:00Z',
    originalAmount: '200000.00',
    discountAmount: '0.00',
    totalAmount: '200000.00',
    paymentStatus: PaymentStatus.Succeeded,
    paymentMethod: PaymentMethod.VnPay,
    gameId: gameB,
    gameTitle: 'Star Forge',
    coverImageUrl: null,
  },
  {
    id: failedId,
    orderCode: 'ORD-FAIL-03',
    status: OrderStatus.Cancelled,
    currency: 'VND',
    createdAt: '2026-12-19T08:00:00Z',
    paidAt: null,
    originalAmount: '150000.00',
    discountAmount: '0.00',
    totalAmount: '150000.00',
    paymentStatus: PaymentStatus.Failed,
    paymentMethod: PaymentMethod.Mock,
    gameId: gameB,
    gameTitle: 'Star Forge',
    coverImageUrl: null,
  },
];

function pageOf(items: OrderSummary[], pageNumber = 1, totalCount = items.length, totalPages = 1): Page<OrderSummary> {
  return { pageNumber, pageSize: 10, totalCount, totalPages, items };
}

describe('OrderHistory page', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let auth: AuthService;

  const view = () => harness.routeNativeElement!;
  const render = () => { TestBed.tick(); harness.detectChanges(); };

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: WalletBalanceStore, useValue: { summary: () => null, ensureLoaded: () => undefined, refresh: () => undefined, setSummary: () => undefined } },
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
    const done = firstValueFrom(auth.login({ email: 'buyer@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'orders.fixture.signature',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 120_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({
      id: 'user-1',
      displayName: 'Order Buyer',
      email: 'buyer@example.test',
      roles: ['User'],
    });
    await done;
  }

  it('redirects guests to login with /orders returnUrl', async () => {
    harness = await RouterTestingHarness.create('/orders');
    render();
    expect(TestBed.inject(Router).url).toBe('/login?returnUrl=%2Forders');
  });

  it('loads and renders orders with status badges, payment methods, and continue payment link for pending orders', async () => {
    await login();
    harness = await RouterTestingHarness.create('/orders');
    render();
    expect(view().querySelector('[role=status]')?.textContent).toContain('Đang tải lịch sử đơn hàng');

    const req = http.expectOne(r => r.url === myOrdersUrl && r.params.get('pageNumber') === '1' && r.params.get('pageSize') === '10');
    expect(req.request.headers.get('Authorization')).toBe('Bearer orders.fixture.signature');
    expect(req.request.params.has('status')).toBe(false);
    req.flush(pageOf(sampleItems));
    render();

    const cards = view().querySelectorAll('.order-card');
    expect(cards.length).toBe(3);
    expect(view().textContent).toContain('ORD-PENDING-01');
    expect(view().textContent).toContain('Cyber Tactics');
    expect(view().textContent).toContain('240.000 ₫');
    expect(view().textContent).toContain('300.000 ₫');
    expect(view().textContent).toContain('Chờ thanh toán');
    expect(view().textContent).toContain('VNPay');
    expect(view().textContent).toContain('Thành công');
    expect(view().textContent).toContain('Thanh toán mô phỏng');
    expect(view().textContent).toContain('Thất bại');

    const continueLink = view().querySelector(`a[href="/checkout/${pendingId}"]`);
    expect(continueLink?.textContent).toContain('Tiếp tục thanh toán');
    expect(view().querySelector(`a[href="/checkout/${paidId}/result"]`)?.textContent).toContain('Xem chi tiết');
    expect(view().querySelector(`a[href="/store/games/${gameA}"]`)).not.toBeNull();
  });

  it('filters by status and preserves active status when paginating', async () => {
    await login();
    harness = await RouterTestingHarness.create('/orders');
    render();
    http.expectOne(r => r.url === myOrdersUrl && r.params.get('pageNumber') === '1').flush(pageOf(sampleItems));
    render();

    const chips = [...view().querySelectorAll<HTMLButtonElement>('.filter-chip')];
    chips.find(chip => chip.textContent?.trim() === 'Thành công')!.click();
    render();

    const filteredReq = await vi.waitFor(() => http.expectOne(r =>
      r.url === myOrdersUrl && r.params.get('pageNumber') === '1' && r.params.get('status') === String(OrderStatus.Paid)));
    filteredReq.flush(pageOf([sampleItems[1]], 1, 15, 2));
    render();

    const nextButton = [...view().querySelectorAll<HTMLButtonElement>('.paging button')]
      .find(btn => btn.textContent?.trim() === 'Trang sau')!;
    nextButton.click();
    render();

    const page2Req = await vi.waitFor(() => http.expectOne(r =>
      r.url === myOrdersUrl && r.params.get('pageNumber') === '2' && r.params.get('status') === String(OrderStatus.Paid)));
    page2Req.flush(pageOf([sampleItems[1]], 2, 15, 2));
    render();

    expect(view().querySelector('.page-info')?.textContent).toContain('Trang 2 / 2');
  });

  it('shows empty state and error recovery cleanly', async () => {
    await login();
    harness = await RouterTestingHarness.create('/orders');
    render();
    http.expectOne(r => r.url === myOrdersUrl).flush('', { status: 500, statusText: 'Server Error' });
    render();
    expect(view().querySelector('[role=alert]')).not.toBeNull();

    view().querySelector<HTMLButtonElement>('.state button')!.click();
    render();
    http.expectOne(r => r.url === myOrdersUrl).flush(pageOf([], 1, 0, 0));
    render();
    expect(view().textContent).toContain('Bạn chưa có đơn hàng nào');
    expect(view().querySelector('a[href="/store/games"]')).not.toBeNull();
  });

  it('exposes the Order History link inside StoreHeader account menu', async () => {
    await login();
    const fixture = TestBed.createComponent(StoreHeader);
    fixture.detectChanges();
    http.expectOne(r => r.url.startsWith('/api/v1/notifications')).flush({ unreadCount: 0 });
    fixture.detectChanges();
    const link = fixture.nativeElement.querySelector('a[href="/orders"]');
    expect(link?.textContent).toContain('Lịch sử đơn hàng');
  });
});

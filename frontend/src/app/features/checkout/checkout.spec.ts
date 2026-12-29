import { ReviewApiService } from '../../core/services/review-api.service';
import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom, of } from 'rxjs';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { postLoginUrl } from '../../core/auth/auth.guards';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { MockPaymentOutcome, Order, OrderStatus, PaymentStatus } from '../../core/models/order.models';

const base = '/api/v1/orders';
const id = 'c3c8526c-aa76-43e7-8f73-f57aab31e579';
const gameId = '144d1387-dc08-4c39-99c2-a2665a43b2b8';
const gameRoute = '/store/games/' + gameId;
const orderRoute = '/checkout/' + id;
const orderUrl = base + '/' + id;
const gameUrl = '/api/v1/games/' + gameId;
const libraryGameUrl = '/api/v1/library/my/' + gameId;
const pending: Order = {
  id, orderCode: 'ORD-test', status: OrderStatus.Pending, currency: 'VND',
  createdAt: '2026-11-24T00:00:00Z', paidAt: null, originalAmount: '459000.00', discountAmount: '91800.00',
  totalAmount: '367200.00', items: [{ gameId, gameTitle: 'Signal Tower', categories: ['Action'], coverImageUrl: null, unitPrice: '459000.00' }],
  paymentStatus: null, paymentMessage: null, ownershipGranted: false, mockPaymentAvailable: true,
};
const paid: Order = { ...pending, status: OrderStatus.Paid, paymentStatus: PaymentStatus.Succeeded, ownershipGranted: true };
const game = {
  id: gameId, title: pending.items[0].gameTitle, status: 1, currency: 'VND', price: 500000,
  discountPercent: 20, categories: [], media: [], description: 'Explore the frontier.',
  coverImageUrl: null, bannerImageUrl: null, trailerUrl: null, mockPaymentAvailable: true,
};

describe('Phase 7 checkout', () => {
  let http: HttpTestingController;
  let router: Router;
  let harness: RouterTestingHarness;
  const view = () => harness.routeNativeElement!;
  const render = () => harness.detectChanges();
  const click = (selector: string) => view().querySelector<HTMLElement>(selector)!.click();

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [
      provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
      { provide: ReviewApiService, useValue: {
        list: () => of({ items: [], totalPages: 0 }), summary: () => of({ averageRating: 0, totalReviews: 0 }), mine: () => of(null),
      } },
    ] });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  async function signIn() {
    const login = firstValueFrom(TestBed.inject(AuthService).login({ email: 'checkout@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'checkout.fixture.signature', tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({ id: 'fixture-user', email: 'checkout@example.test', displayName: 'Tester', roles: ['User'] });
    await login;
  }

  async function open(path: string, user = true) {
    if (user) await signIn();
    harness = await RouterTestingHarness.create(path);
  }

  async function confirmGameIsUnowned() {
    const ownership = await vi.waitFor(() => http.expectOne(libraryGameUrl));
    ownership.flush({ code: 'library_game_not_found' }, { status: 404, statusText: 'Not Found' });
    const wishlist = await vi.waitFor(() => http.expectOne('/api/v1/wishlist/my/' + gameId));
    wishlist.flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    render();
  }

  it('takes a guest from Buy Game to login with a safe return URL and never creates an order', async () => {
    await open(gameRoute, false);
    http.expectOne(gameUrl).flush(game);
    render();
    click('.buy');
    await vi.waitFor(() => expect(router.url).toContain('/login?'));
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe(gameRoute);
    expect(postLoginUrl(router, orderRoute + '/result').toString()).toBe(orderRoute + '/result');
    expect(postLoginUrl(router, '//external.test/checkout').toString()).toBe('/profile');
    http.expectNone(base);
  });

  it('guards checkout links directly and preserves the existing order in the return URL', async () => {
    await open(orderRoute + '/payment', false);
    expect(router.url).toContain('/login?');
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe(orderRoute + '/payment');
    http.expectNone(orderUrl);
  });

  it('posts only gameId with the auth interceptor and reviews the server price snapshot', async () => {
    await open(gameRoute);
    const load = http.expectOne(gameUrl);
    expect(load.request.headers.has('Authorization')).toBe(false);
    load.flush(game);
    render();
    await confirmGameIsUnowned();
    click('.buy');
    click('.buy');
    const create = http.expectOne({ method: 'POST', url: base });
    expect(create.request.body).toEqual({ gameId });
    expect(create.request.headers.get('Authorization')).toBe('Bearer checkout.fixture.signature');
    create.flush(pending, { status: 201, statusText: 'Created' });
    const order = await vi.waitFor(() => http.expectOne({ method: 'GET', url: orderUrl }));
    order.flush(pending);
    render();
    expect(view().textContent).toContain('Kiểm tra đơn hàng');
    expect(view().textContent).toContain('459.000 ₫');
    expect(view().textContent).toContain('91.800 ₫');
    expect(view().textContent).toContain('367.200 ₫');
    expect(view().textContent).not.toContain('400.000 ₫');
    expect(view().textContent).toContain('Cổng thanh toán VNPay');
    expect(view().textContent).toContain('Ví của tôi');
    expect(view().textContent).toContain('Thanh toán mô phỏng');
    expect(view().querySelector('.primary-action')?.getAttribute('href')).toBe(orderRoute + '/payment');
  });

  it('verifies a duplicate order with the Library before linking to the owned game', async () => {
    await open(gameRoute);
    http.expectOne(gameUrl).flush(game);
    render();
    await confirmGameIsUnowned();
    click('.buy');
    http.expectOne(base).flush({ code: 'game_already_owned' }, { status: 409, statusText: 'Conflict' });
    render();
    expect(view().querySelector<HTMLButtonElement>('.buy')?.disabled).toBe(true);
    expect(view().querySelector('[role=alert]')?.textContent).toContain('Bạn đã sở hữu');
    expect(view().querySelector(`a[href="/library/${gameId}"]`)).toBeNull();

    http.expectOne(libraryGameUrl).flush(null, { status: 404, statusText: 'Not Found' });
    render();
    expect(view().querySelector(`a[href="/library/${gameId}"]`)).toBeNull();
    click('.buy');
    http.expectNone(base);

    click('.price-card button.button-secondary');
    http.expectOne(libraryGameUrl).flush({ code: 'library_game_not_found' }, { status: 404, statusText: 'Not Found' });
    render();
    expect(view().querySelector<HTMLButtonElement>('.buy')?.disabled).toBe(true);
    expect(view().querySelector(`a[href="/library/${gameId}"]`)).toBeNull();

    click('.price-card button.button-secondary');
    http.expectOne(libraryGameUrl).flush({ gameId, isOwned: true });
    render();
    expect(view().querySelector<HTMLButtonElement>('.buy')?.disabled).toBe(true);
    expect(view().querySelector('.buy')?.textContent).toContain('Đã sở hữu');
    expect(view().querySelector(`a[href="/library/${gameId}"]`)).not.toBeNull();
  });

  it('hides Mock Payment and defaults to VNPay when backend disables Mock Payment while keeping Buy button enabled', async () => {
    await open(gameRoute);
    http.expectOne(gameUrl).flush({ ...game, mockPaymentAvailable: false });
    render();
    await confirmGameIsUnowned();
    expect(view().querySelector<HTMLButtonElement>('.buy')?.disabled).toBe(false);
    await harness.navigateByUrl(orderRoute + '/payment');
    http.expectOne(orderUrl).flush({ ...pending, mockPaymentAvailable: false });
    render();
    const methodButtons = [...view().querySelectorAll<HTMLButtonElement>('.payment-methods button')];
    expect(methodButtons.map(btn => btn.textContent?.trim())).toEqual(['VNPay', 'Ví của tôi']);
    expect(methodButtons[0].getAttribute('aria-pressed')).toBe('true');
    expect(view().querySelector('[role=alert]')).toBeNull();
    expect(view().querySelector('.primary-action')?.textContent?.trim()).toBe('Thanh toán qua VNPay');
    http.expectNone(orderUrl + '/mock-payment');
  });

  it('shows loading and handles protected review errors without creating an order on refresh', async () => {
    await open(orderRoute);
    expect(view().querySelector('[role=status]')?.textContent).toContain('Đang tải');
    http.expectOne(orderUrl).flush('', { status: 403, statusText: 'Forbidden' });
    render();
    expect(view().querySelector('[role=alert]')?.textContent).toContain('không có quyền');
    click('button');
    http.expectOne({ method: 'GET', url: orderUrl }).flush('', { status: 404, statusText: 'Not Found' });
    render();
    expect(view().querySelector('[role=alert]')?.textContent).toContain('không khả dụng');
    http.expectNone(base);
  });

  it('sends one payment attempt on double click and verifies success with a GET', async () => {
    await open(orderRoute + '/payment');
    http.expectOne(orderUrl).flush(pending);
    render();
    click('.primary-action');
    click('.primary-action');
    const payment = http.expectOne({ method: 'POST', url: orderUrl + '/mock-payment' });
    expect(payment.request.body).toEqual({ outcome: MockPaymentOutcome.Success });
    expect(payment.request.headers.get('Authorization')).toBe('Bearer checkout.fixture.signature');
    render();
    expect(view().querySelector<HTMLButtonElement>('.primary-action')?.disabled).toBe(true);
    payment.flush({ orderStatus: OrderStatus.Paid, paymentStatus: PaymentStatus.Succeeded, orderId: id });

    const verify = await vi.waitFor(() => http.expectOne({ method: 'GET', url: orderUrl }));
    verify.flush(pending);
    render();
    expect(view().querySelector('h1')?.textContent).toContain('Đơn hàng đang chờ thanh toán');
    expect(view().textContent).not.toContain('Thanh toán thành công');
    click('button');
    http.expectOne(orderUrl).flush(paid);
    render();
    expect(view().querySelector('h1')?.textContent).toContain('Thanh toán thành công');
    expect(view().textContent).toContain('đã thuộc bộ sưu tập của bạn');
  });

  it('shows Mock Payment card inside Mock tab even when pending order had a prior VNPay attempt', async () => {
    await open(orderRoute + '/payment');
    http.expectOne(orderUrl).flush({ ...pending, paymentMethod: 1, paymentStatus: PaymentStatus.Pending });
    render();

    const methodCard = view().querySelector('.method')!;
    expect(methodCard.textContent).toContain('Thanh toán mô phỏng');
    expect(methodCard.textContent).not.toContain('VNPay');

    const tabs = [...view().querySelectorAll<HTMLButtonElement>('.payment-methods button')];
    tabs.find(tab => tab.textContent?.trim() === 'VNPay')!.click();
    render();
    expect(view().querySelector('.method')?.textContent).toContain('Cổng thanh toán VNPay');

    tabs.find(tab => tab.textContent?.trim() === 'Thanh toán mô phỏng')!.click();
    render();
    expect(view().querySelector('.method')?.textContent).toContain('Thanh toán mô phỏng');
    expect(view().querySelector('.method')?.textContent).not.toContain('VNPay');
  });

  it('posts the mock failure outcome and gets a failed order from the server', async () => {
    await open(orderRoute + '/payment');
    http.expectOne(orderUrl).flush(pending);
    render();
    click('.payment-actions .button-secondary');
    const payment = http.expectOne(orderUrl + '/mock-payment');
    expect(payment.request.body).toEqual({ outcome: MockPaymentOutcome.Failure });
    payment.flush({ orderId: id, orderStatus: OrderStatus.Cancelled, paymentStatus: PaymentStatus.Failed });
    const verify = await vi.waitFor(() => http.expectOne(orderUrl));
    verify.flush({ ...pending, status: OrderStatus.Cancelled, paymentStatus: PaymentStatus.Failed, paymentMessage: 'Fixture decline' });
    render();
    expect(view().querySelector('h1')?.textContent).toContain('Thanh toán thất bại');
    expect(view().textContent).toContain('Fixture decline');
    expect(view().textContent).not.toContain('đã thuộc bộ sưu tập của bạn');
  });

  it('offers a server status check after an interrupted payment without automatically sending another attempt', async () => {
    await open(orderRoute + '/payment');
    http.expectOne(orderUrl).flush(pending);
    render();
    click('.primary-action');
    const payment = http.expectOne({ method: 'POST', url: orderUrl + '/mock-payment' });
    payment.error(new ProgressEvent('error'));
    render();
    expect(view().querySelector('[role=alert]')?.textContent).toContain('Không thể kết nối mạng');
    click('[role=alert] a');
    const status = await vi.waitFor(() => http.expectOne({ method: 'GET', url: orderUrl }));
    status.flush(paid);
    render();
    expect(view().querySelector('h1')?.textContent).toContain('Thanh toán thành công');
    http.expectNone({ method: 'POST', url: orderUrl + '/mock-payment' });
  });

  it('times out a stalled confirmation and requires a status check before sending another payment', async () => {
    await open(orderRoute + '/payment');
    http.expectOne(orderUrl).flush(pending);
    render();
    click('.primary-action');
    const payment = http.expectOne({ method: 'POST', url: orderUrl + '/mock-payment' });
    expect(payment.request.timeout).toBe(15_000);
    payment.error(new ProgressEvent('timeout'));
    render();
    expect(view().querySelector('[role=alert]')?.textContent).toContain('Kiểm tra trạng thái đơn hàng');
    expect(view().querySelector<HTMLButtonElement>('.primary-action')?.disabled).toBe(true);
    expect(view().querySelector<HTMLButtonElement>('.payment-actions button.button-secondary')?.disabled).toBe(true);
    http.expectNone({ method: 'POST', url: orderUrl + '/mock-payment' });
  });

  it('renders the cents from a large authoritative order total without converting it to Number', async () => {
    await open(orderRoute);
    http.expectOne(orderUrl).flush({ ...pending, originalAmount: '9999999999999999.99', discountAmount: '0.00', totalAmount: '9999999999999999.99' });
    render();
    expect(view().querySelector('.total dd')?.textContent).toContain('9.999.999.999.999.999,99 ₫');
  });

  it('gets result state again on direct navigation and ignores success in the URL', async () => {
    await open(orderRoute + '/result?status=success');
    http.expectOne(orderUrl).flush({ ...paid, ownershipGranted: false });
    render();
    expect(view().querySelector('h1')?.textContent).toContain('Kết quả thanh toán');
    expect(view().textContent).toContain('chưa xác nhận quyền sở hữu');
    http.expectNone(req => req.method === 'POST' && req.url.startsWith(base));
  });

  it('lands on the result of a free claim without a payment POST', async () => {
    await open(gameRoute);
    http.expectOne(gameUrl).flush({ ...game, price: 0 });
    render();
    await confirmGameIsUnowned();
    expect(view().querySelector('.buy')?.textContent).toContain('Nhận miễn phí');
    click('.buy');
    const free = { ...paid, totalAmount: '0.00', paymentStatus: null };
    http.expectOne(base).flush(free);
    const verify = await vi.waitFor(() => http.expectOne(orderUrl));
    verify.flush(free);
    render();
    expect(view().querySelector('h1')?.textContent).toContain('Nhận trò chơi thành công');
    http.expectNone(orderUrl + '/mock-payment');
  });
});

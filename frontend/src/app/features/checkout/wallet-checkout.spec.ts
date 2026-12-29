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
import { Order, OrderStatus, PaymentMethod, PaymentStatus } from '../../core/models/order.models';
import { WalletCheckoutReceipt, WalletStatus } from '../../core/models/wallet.models';
import { paymentMethodLabel } from '../admin/admin-presentation';

const id = '11111111-1111-4111-8111-111111111111';
const game = '22222222-2222-4222-8222-222222222222';
const orderUrl = '/api/v1/orders/' + id;
const route = '/checkout/' + id + '/payment';
const libraryUrl = '/api/v1/library/my/' + game;
const walletUrl = '/api/v1/wallet/my';
const receiptUrl = walletUrl + '/operations/wallet-checkout';
const paymentUrl = orderUrl + '/wallet-payment';
const pending: Order = {
  id, orderCode: 'ORD-test', status: OrderStatus.Pending, currency: 'VND', createdAt: '2026-12-13T00:00:00Z',
  paidAt: null, originalAmount: '300000.00', discountAmount: '174999.50', totalAmount: '125000.50',
  items: [{ gameId: game, gameTitle: 'Giao điểm', coverImageUrl: null, categories: [], unitPrice: '300000.00' }],
  paymentStatus: null, paymentMessage: null, ownershipGranted: false, mockPaymentAvailable: true,
};
const paid: Order = { ...pending, status: OrderStatus.Paid, paymentStatus: PaymentStatus.Succeeded,
  paymentMethod: PaymentMethod.Wallet, ownershipGranted: true };
const wallet = { id: 'wallet', exists: true, balance: '200000.00', currency: 'VND', status: WalletStatus.Active, updatedAtUtc: null };
const receipt: WalletCheckoutReceipt = {
  id: 'receipt', orderId: id, paymentId: 'payment', walletTransactionId: 'ledger', amount: '125000.50', currency: 'VND',
  balanceAfter: '74999.50', orderStatus: OrderStatus.Paid, paymentStatus: PaymentStatus.Succeeded,
  ownedGameId: game, completedAtUtc: '2026-12-13T00:01:00Z',
};

describe('Wallet checkout', () => {
  let server: HttpTestingController;
  let harness: RouterTestingHarness;
  let auth: AuthService;
  const view = () => harness.routeNativeElement!;
  const render = () => { TestBed.tick(); harness.detectChanges(); };
  const button = (title: string) => [...view().querySelectorAll('button')].find(item => item.textContent?.trim() === title);
  const click = (title: string) => { button(title)!.click(); render(); };
  const read = (url: string) => server.expectOne({ method: 'GET', url });
  const post = () => server.expectOne({ method: 'POST', url: paymentUrl });

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [
      provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
    ] });
    auth = TestBed.inject(AuthService);
    server = TestBed.inject(HttpTestingController);
  });
  afterEach(() => { server.verify(); sessionStorage.clear(); vi.useRealTimers(); });

  async function login(alias = 'buyer') {
    const done = firstValueFrom(auth.login({ email: alias + '@example.test', password: 'Fixture!123' }));
    server.expectOne(AUTH_API.login).flush({
      accessToken: `${alias}.fixture.signature`, tokenType: 'Bearer', expiresAt: new Date(Date.now() + 120000).toISOString(),
    });
    read(AUTH_API.me).flush({ id: alias, displayName: alias, email: alias + '@example.test', roles: ['User'] });
    await done;
  }

  async function open(order = pending) {
    await login();
    harness = await RouterTestingHarness.create(route);
    render();
    read(orderUrl).flush(order);
    render();
    click('Ví của tôi');
  }

  function chooseWallet(summary = wallet) {
    read(walletUrl).flush(summary);
    render();
  }

  function confirm() {
    click('Thanh toán bằng ví');
    click('Xác nhận thanh toán bằng ví');
  }

  it('gets the real summary on selection and confirms the exact order snapshot with no POST body', async () => {
    await open();
    chooseWallet();
    expect(view().querySelector('app-wallet-payment')?.textContent).toContain('125.000,50 ₫');
    expect(view().textContent).toContain('200.000 ₫');
    click('Thanh toán bằng ví');
    expect(view().textContent).toContain('Bạn có muốn thanh toán 125.000,50 ₫ bằng ví?');
    server.expectNone(paymentUrl);
    const confirm = button('Xác nhận thanh toán bằng ví')!;
    confirm.click();
    confirm.click();
    render();
    const request = post();
    expect(request.request.body).toBeNull();
    expect(request.request.headers.get('Authorization')).toBe('Bearer buyer.fixture.signature');
    expect(request.request.headers.get('Idempotency-Key')).toMatch(/^[a-f0-9-]{14}4[a-f0-9-]{21}$/i);
    expect(button('Thanh toán mô phỏng')?.disabled).toBe(true);
    expect(view().textContent).toContain('200.000 ₫');
    request.flush(receipt);
    render();
    expect(view().textContent).not.toContain('Thanh toán bằng ví thành công');
    read(orderUrl).flush(paid);
    expect(view().textContent).not.toContain('Thanh toán bằng ví thành công');
    read(libraryUrl).flush({ gameId: game, isOwned: true });
    render();
    read(walletUrl).flush({ ...wallet, balance: '74999.50' });
    render();
    expect(view().textContent).toContain('Thanh toán bằng ví thành công');
    expect(view().textContent).toContain('74.999,50 ₫');
    expect(view().querySelector('app-wallet-payment a[href="/library"]')).not.toBeNull();
  });

  it('reads feature OFF without exposing the submit action and keeps Mock available', async () => {
    await open();
    read(walletUrl).flush({ code: 'wallet_unavailable' }, { status: 404, statusText: 'Not Found' });
    render();
    expect(view().textContent).toContain('Ví hiện chưa được mở');
    expect(button('Thanh toán bằng ví')).toBeUndefined();
    click('Thanh toán mô phỏng');
    click('Xác nhận thanh toán');
    const mocked = server.expectOne({ method: 'POST', url: orderUrl + '/mock-payment' });
    mocked.flush({ code: 'simulate' }, { status: 409, statusText: 'Conflict' });
    server.expectNone(paymentUrl);
  });

  it.each([
    [{ ...wallet, status: WalletStatus.Frozen }, 'Ví đang bị khóa'],
    [{ ...wallet, balance: '125000.49' }, 'Số dư ví không đủ'],
    [{ ...wallet, exists: false, id: '', balance: '0.00' }, 'Bạn chưa có ví'],
  ] as const)('prevents a wallet payment when the server summary is ineligible', async (value, message) => {
    await open();
    chooseWallet(value);
    expect(view().textContent).toContain(message);
    expect(button('Thanh toán bằng ví')).toBeUndefined();
    server.expectNone(paymentUrl);
  });

  it('shows authoritative insufficient funds if the wallet changed just before debit', async () => {
    await open();
    chooseWallet();
    confirm();
    post().flush({ code: 'insufficient_funds' }, { status: 409, statusText: 'Conflict' });
    render();
    read(walletUrl).flush({ ...wallet, balance: '10000.00' });
    render();
    expect(view().textContent).toContain('Số dư ví không đủ');
    expect(view().querySelector('a[href="/wallet/topups/new"]')).not.toBeNull();
    server.expectNone(paymentUrl);
  });

  it('keeps one idempotency key and locks Mock through timeout and explicit retry', async () => {
    await open();
    chooseWallet();
    click('Thanh toán bằng ví');
    const confirm = button('Xác nhận thanh toán bằng ví')!;
    vi.useFakeTimers();
    try {
      confirm.click();
      const initial = post();
      vi.advanceTimersByTime(12000);
      expect(initial.cancelled).toBe(true);
      const key = initial.request.headers.get('Idempotency-Key');
      render();
      expect(view().textContent).toContain('hết thời gian chờ');
      expect(button('Thanh toán mô phỏng')?.disabled).toBe(true);
      server.expectNone(paymentUrl);
      click('Gửi lại cùng yêu cầu');
      const retried = post();
      expect(retried.request.headers.get('Idempotency-Key')).toBe(key);
      retried.flush({ code: 'operation_outcome_unknown' }, { status: 503, statusText: 'Unavailable' });
      render();
      click('Tra biên nhận');
      const lookup = read(receiptUrl);
      expect(lookup.request.headers.get('Idempotency-Key')).toBe(key);
      lookup.flush(receipt);
      render();
      read(orderUrl).flush(paid);
      read(libraryUrl).flush({ gameId: game, isOwned: true });
      render();
      read(walletUrl).flush({ ...wallet, balance: '74999.50' });
      render();
      expect(view().textContent).toContain('Thanh toán bằng ví thành công');
      server.expectNone(paymentUrl);
    } finally { vi.useRealTimers(); }
  });

  it('keeps a committed response under verification when Library cannot be confirmed', async () => {
    await open();
    chooseWallet();
    confirm();
    post().flush(receipt);
    render();
    read(orderUrl).flush(paid);
    read(libraryUrl).flush({ code: 'library_game_not_found' }, { status: 404, statusText: 'Not Found' });
    render();
    expect(view().textContent).toContain('Chưa xác minh được đơn hàng và quyền sở hữu');
    expect(button('Gửi lại cùng yêu cầu')).toBeUndefined();
    expect(button('Thanh toán mô phỏng')?.disabled).toBe(true);
    click('Kiểm tra lại đơn hàng và thư viện');
    read(orderUrl).flush(paid);
    read(libraryUrl).flush({ gameId: game, isOwned: true });
    render();
    read(walletUrl).flush({ ...wallet, balance: '74999.50' });
    render();
    expect(view().textContent).toContain('Thanh toán bằng ví thành công');
    server.expectNone(paymentUrl);
  });

  it('does not claim Wallet success if read-only recovery shows Mock won', async () => {
    await open();
    chooseWallet();
    confirm();
    post().error(new ProgressEvent('error'));
    render();
    click('Kiểm tra đơn hàng và thư viện');
    read(orderUrl).flush({ ...paid, paymentMethod: PaymentMethod.Mock });
    render();
    expect(view().textContent).toContain('phương thức khác');
    expect(view().textContent).not.toContain('Thanh toán bằng ví thành công');
    expect(button('Thanh toán bằng ví')).toBeUndefined();
    server.expectNone(libraryUrl);
  });

  it('cancels an old Wallet summary on a new account and drops its selected payment method', async () => {
    await open();
    const stale = read(walletUrl);
    auth.logout();
    await login('other');
    render();
    expect(stale.cancelled).toBe(true);
    expect(view().querySelector('app-wallet-payment')).toBeNull();
    read(orderUrl).flush({}, { status: 404, statusText: 'Not Found' });
    render();
    expect(view().textContent).not.toContain('200.000');
  });

  it('does not reuse an old in-flight payment after signing in again', async () => {
    await open();
    chooseWallet();
    confirm();
    const old = post();
    auth.logout();
    await login('other');
    render();
    expect(old.cancelled).toBe(true);
    read(orderUrl).flush({}, { status: 404, statusText: 'Not Found' });
    render();
    server.expectNone(receiptUrl);
    server.expectNone(paymentUrl);
    expect(TestBed.inject(Router).url).toBe(route);
  });

  it('allows switching from a prior pending or failed VNPay attempt to Wallet on a pending order', async () => {
    const withPendingVnPay: Order = {
      ...pending,
      paymentMethod: PaymentMethod.VnPay,
      paymentStatus: PaymentStatus.Pending,
    };
    await open(withPendingVnPay);
    chooseWallet();
    expect(view().textContent).not.toContain('không đủ điều kiện thanh toán bằng ví');
    expect(button('Thanh toán bằng ví')).toBeDefined();
    confirm();
    const request = post();
    request.flush(receipt);
    render();
    read(orderUrl).flush(paid);
    read(libraryUrl).flush({ gameId: game, isOwned: true });
    render();
    read(walletUrl).flush({ ...wallet, balance: '74999.50' });
    render();
    expect(view().textContent).toContain('Thanh toán bằng ví thành công');
  });

  it('labels Wallet as a simulated method without changing prior enum labels', () => {
    expect(paymentMethodLabel(PaymentMethod.Mock)).toBe('Thanh toán mô phỏng');
    expect(paymentMethodLabel(PaymentMethod.VnPay)).toBe('VnPay');
    expect(paymentMethodLabel(PaymentMethod.Wallet)).toBe('Ví (mô phỏng)');
  });
});

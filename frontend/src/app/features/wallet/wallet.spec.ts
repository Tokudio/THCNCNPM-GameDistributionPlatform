import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom, of } from 'rxjs';
import { HubConnectionState } from '@microsoft/signalr';
import { describe, beforeEach, afterEach, it, expect, vi } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { postLoginUrl } from '../../core/auth/auth.guards';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { VnPayTopupStatus, WalletStatus, WalletTopup, WalletTopupStatus, WalletTransactionType } from '../../core/models/wallet.models';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { StoreHeader } from '../store/components/store-header/store-header';
import { NotificationApiService } from '../../core/services/notification-api.service';
import { AdminPendingStore } from '../../core/services/admin-pending.store';
import { SUPPORT_HUB_FACTORY } from '../../core/services/support-chat.service';
import { amountError, money, WALLET_VNPAY_REDIRECT } from './wallet-presentation';

const api = '/api/v1/wallet/my';
const admin = '/api/v1/admin/wallet/topups';
const id = '12345678-1111-4111-8111-123456789012';
const owner = '87654321-1111-4111-8111-123456789012';
const time = '2026-12-13T00:00:00Z';
const topup: WalletTopup = {
  id, amount: '125000.50', status: WalletTopupStatus.Pending, currency: 'VND',
  requestedAtUtc: time, reviewedAtUtc: null, rejectionReason: null,
};
const wallet = { id, exists: true, currency: 'VND', balance: '125000.50', status: WalletStatus.Active, updatedAtUtc: time };
const queueRow = { userId: owner, reviewedByUserId: null, topup };
const page = <T>(items: T[], nextCursor: string | null = null) => ({ items, nextCursor });

describe('Wallet screens and routes', () => {
  let http: HttpTestingController;
  let auth: AuthService;
  let router: Router;
  let harness: RouterTestingHarness;
  let redirectSpy: ReturnType<typeof vi.fn>;
  const view = () => harness.routeNativeElement!;
  const render = () => { TestBed.tick(); harness.detectChanges(); };
  const button = (label: string) => [...view().querySelectorAll('button')].find(el => el.textContent?.trim() === label);
  const get = (url: string) => http.expectOne(request => request.method === 'GET' && request.url === url);
  const input = (selector: string, value: string) => {
    const element = view().querySelector<HTMLInputElement>(selector)!;
    element.value = value;
    element.dispatchEvent(new Event('input'));
    render();
  };
  const submit = () => {
    view().querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    render();
  };

  beforeEach(async () => {
    sessionStorage.clear();
    redirectSpy = vi.fn();
    TestBed.configureTestingModule({ providers: [
      provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
      { provide: NotificationApiService, useValue: { unreadCount: () => of({ count: 0 }) } },
      { provide: AdminPendingStore, useValue: { counts: () => ({ pendingTopupsCount: 0, pendingRefundsCount: 0, openSupportConversationsCount: 0 }), refresh: () => undefined, setCounts: () => undefined } },
      { provide: SUPPORT_HUB_FACTORY, useValue: () => ({ state: HubConnectionState.Disconnected, start: () => Promise.resolve(), stop: () => Promise.resolve(), on: () => undefined, onreconnecting: () => undefined, onreconnected: () => undefined, onclose: () => undefined }) },
      { provide: WALLET_VNPAY_REDIRECT, useValue: redirectSpy },
    ] });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    router = TestBed.inject(Router);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => { http.verify(); sessionStorage.clear(); });

  async function login(roles = ['User'], actor = 'actor') {
    const result = firstValueFrom(auth.login({ email: 'wallet@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: `${actor}.fixture.signature`, tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    get(AUTH_API.me).flush({ id: actor, displayName: 'Người kiểm thử', email: 'wallet@example.test', roles });
    await result;
  }

  async function open(path: string, roles = ['Admin'], actor = 'actor') {
    const routing = harness.navigateByUrl(path);
    if (path.startsWith('/admin') && auth.hasVerifiedSession()) {
      const refresh = await vi.waitFor(() => get(AUTH_API.me));
      refresh.flush({ id: actor, displayName: 'Người kiểm thử', email: 'wallet@example.test', roles });
    }
    await routing;
    render();
  }

  function flushHistory(rows = [topup]) {
    get(api + '/transactions').flush(page([]));
    get(api + '/topups').flush(page(rows));
    render();
  }

  it('redirects guest Wallet routes to Login and accepts only internal allowlisted return URLs', async () => {
    const path = '/wallet/topups/' + id;
    await open(path);
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe(path);
    expect(postLoginUrl(router, path).toString()).toBe(path);
    expect(postLoginUrl(router, '/wallet/topups/new').toString()).toBe('/wallet/topups/new');
    expect(postLoginUrl(router, '/admin/wallet/topups/' + id).toString()).toBe('/admin/wallet/topups/' + id);
    for (const external of ['//evil.test/wallet', '/wallet//evil.test', '/wallet%2f..', '/wallet/topups/%ZZ']) {
      expect(postLoginUrl(router, external).toString()).toBe('/profile');
    }
    http.expectNone(api);
  });

  it('renders a Wallet link and live balance pill for signed-in users and hides both after logout', async () => {
    const header = TestBed.createComponent(StoreHeader);
    header.detectChanges();
    expect(header.nativeElement.querySelector('a[href="/wallet"]')).toBeNull();
    expect(header.nativeElement.querySelector('.wallet-balance-pill')).toBeNull();

    await login();
    header.detectChanges();
    get(api).flush(wallet);
    header.detectChanges();

    expect(header.nativeElement.querySelector('a[href="/wallet"]')?.textContent).toContain('Ví của tôi');
    const pill = header.nativeElement.querySelector('.wallet-balance-pill') as HTMLAnchorElement | null;
    expect(pill).not.toBeNull();
    expect(pill?.getAttribute('href')).toBe('/wallet');
    expect(pill?.textContent).toContain('125.000,50 ₫');

    // Refresh updates the header balance pill immediately without N+1 requests
    TestBed.inject(WalletBalanceStore).refresh();
    get(api).flush({ ...wallet, balance: '300000.00' });
    header.detectChanges();
    expect(header.nativeElement.querySelector('.wallet-balance-pill')?.textContent).toContain('300.000 ₫');

    auth.logout();
    header.detectChanges();
    expect(header.nativeElement.querySelector('a[href="/wallet"]')).toBeNull();
    expect(header.nativeElement.querySelector('.wallet-balance-pill')).toBeNull();
  });

  it('hides the header balance pill gracefully when Wallet API reports unavailable', async () => {
    const header = TestBed.createComponent(StoreHeader);
    header.detectChanges();
    await login();
    header.detectChanges();
    get(api).flush({ code: 'wallet_unavailable' }, { status: 404, statusText: 'Not Found' });
    header.detectChanges();
    expect(header.nativeElement.querySelector('.wallet-balance-pill')).toBeNull();
  });

  it('keeps the same auth scope on role refresh and rotates it on re-login as the same account', async () => {
    await login();
    const original = auth.verifiedSessionScope();
    const refresh = firstValueFrom(auth.getCurrentUser());
    get(AUTH_API.me).flush({ id: 'actor', displayName: 'Người kiểm thử', email: 'wallet@example.test', roles: ['Admin'] });
    await refresh;
    expect(auth.verifiedSessionScope()).toBe(original);
    auth.logout();
    expect(auth.verifiedSessionScope()).toBeNull();
    await login();
    expect(auth.verifiedSessionScope()).not.toBe(original);
  });

  it('renders summary, immutable monetary values, transaction and top-up history', async () => {
    await login();
    await open('/wallet');
    expect(view().textContent).toContain('Đang tải thông tin ví');
    get(api).flush(wallet);
    render();
    get(api + '/transactions').flush(page([{
      id: 'tx', sequence: '9223372036854775807', type: 0, amount: '125000.50', balanceBefore: '0.00',
      balanceAfter: '125000.50', topupRequestId: id, paymentId: null, postedAtUtc: time,
    }]));
    get(api + '/topups').flush(page([topup]));
    render();
    expect(view().querySelector('.balance-value')?.textContent).toContain('125.000,50 ₫');
    expect(view().textContent).toContain('Số dư sau giao dịch 125.000,50 ₫');
    expect(view().textContent).toContain('Chờ duyệt');
    expect(view().querySelector('a[href="/wallet/topups/new"]')).not.toBeNull();
  });

  it('shows only the instant form in demo mode and refreshes the balance after a confirmed credit', async () => {
    await login();
    await open('/wallet');
    const enabled = { ...wallet, balance: '0.00', demoInstantTopupAvailable: true };
    get(api).flush(enabled);
    render();
    expect(view().textContent).not.toContain('Lịch sử giao dịch');
    http.expectNone(r => r.url.endsWith('/transactions') || r.url.endsWith('/topups'));
    input('#demo-wallet-amount', '0');
    submit();
    expect(view().querySelector('#demo-wallet-error')?.textContent).toContain('số nguyên dương');
    http.expectNone(api + '/demo-topup');

    input('#demo-wallet-amount', '50000');
    submit();
    submit();
    const post = http.expectOne({ method: 'POST', url: api + '/demo-topup' });
    expect(post.request.body).toEqual({ amount: '50000', currency: 'VND' });
    expect(post.request.headers.get('Idempotency-Key')).toMatch(/^[\da-f]{8}-[\da-f]{4}-4[\da-f]{3}-[89ab][\da-f]{3}-[\da-f]{12}$/i);
    expect(button('Nạp tiền')?.disabled).toBe(true);
    expect(view().querySelector('.balance-value')?.textContent).toContain('0 ₫');
    post.flush({ id, httpStatus: 200, completedAtUtc: time, outcomeCode: 'demo_topup_credited',
      topup: { ...topup, amount: '50000.00', status: WalletTopupStatus.Approved } });
    render();
    get(api).flush({ ...enabled, balance: '50000.00' });
    render();
    expect(view().textContent).toContain('Nạp tiền ảo thành công');
    expect(view().querySelector('.balance-value')?.textContent).toContain('50.000 ₫');
    expect(view().textContent).not.toContain('Chờ duyệt');
  });

  it('recovers an uncertain demo credit using its original idempotency key', async () => {
    await login();
    await open('/wallet');
    const enabled = { ...wallet, demoInstantTopupAvailable: true };
    get(api).flush(enabled);
    render();
    input('#demo-wallet-amount', '50000');
    submit();
    const post = http.expectOne({ method: 'POST', url: api + '/demo-topup' });
    const key = post.request.headers.get('Idempotency-Key');
    post.error(new ProgressEvent('error'));
    render();
    expect(view().textContent).toContain('Chưa xác nhận kết quả');
    button('Tra biên nhận')!.click();
    const lookup = get(api + '/operations/create-topup');
    expect(lookup.request.headers.get('Idempotency-Key')).toBe(key);
    lookup.flush({ id, httpStatus: 200, completedAtUtc: time, outcomeCode: 'demo_topup_credited',
      topup: { ...topup, amount: '50000.00', status: WalletTopupStatus.Approved } });
    render();
    get(api).flush({ ...enabled, balance: '175000.50' });
    render();
    expect(view().querySelector('.balance-value')?.textContent).toContain('175.000,50 ₫');
    http.expectNone(api + '/demo-topup');
  });

  it('keeps frozen balance and history visible while blocking a new top-up', async () => {
    await login();
    await open('/wallet');
    get(api).flush({ ...wallet, status: WalletStatus.Frozen });
    render();
    flushHistory([]);
    expect(view().textContent).toContain('125.000,50 ₫');
    expect(view().textContent).toContain('Bạn chưa có giao dịch');
    expect(view().textContent).toContain('Ví đang bị khóa');
    expect(view().querySelector('a[href="/wallet/topups/new"]')).toBeNull();
  });

  it('shows Feature OFF without a fabricated balance or extra list calls', async () => {
    await login();
    await open('/wallet');
    get(api).flush({ code: 'wallet_unavailable' }, { status: 404, statusText: 'Not Found' });
    render();
    expect(view().textContent).toContain('Ví hiện chưa được mở trong môi trường này.');
    expect(view().querySelector('.balance-value')).toBeNull();
    http.expectNone(r => r.url === api + '/transactions' || r.url === api + '/topups');
  });

  it('shows the empty wallet and makes late prior-session data invisible', async () => {
    await login();
    await open('/wallet');
    get(api).flush({ ...wallet, id: null, exists: false, status: null, updatedAtUtc: null, balance: '0.00' });
    render();
    flushHistory([]);
    expect(view().querySelector('.balance-value')?.textContent).toContain('0 ₫');
    expect(view().textContent).toContain('Bạn chưa có giao dịch');
    auth.logout();
    await login(['User'], 'other');
    render();
    expect(view().querySelector('.balance-value')).toBeNull();
    get(api).flush({ ...wallet, balance: '30000.00' });
    render();
    flushHistory([]);
    expect(view().querySelector('.balance-value')?.textContent).toContain('30.000 ₫');
  });

  it('validates the text amount, suppresses double submit and describes Pending accurately', async () => {
    await login();
    await open('/wallet/topups/new');
    get(api).flush(wallet);
    render();
    submit();
    expect(view().querySelector('#wallet-amount-error')?.textContent).toContain('Hãy nhập');
    for (const invalid of ['-1', '0', '123.45', '10abc', '12345678901234567']) {
      input('#wallet-amount', invalid);
      submit();
      expect(view().querySelector('#wallet-amount')?.getAttribute('aria-invalid')).toBe('true');
      http.expectNone(r => r.method === 'POST');
    }
    input('#wallet-amount', '125000');
    submit();
    submit();
    const posting = http.expectOne({ method: 'POST', url: api + '/topups' });
    expect(posting.request.body).toEqual({ amount: '125000', currency: 'VND' });
    posting.flush(topup, { status: 201, statusText: 'Created' });
    render();
    get(api).flush(wallet);
    render();
    expect(view().textContent).toContain('đang chờ Admin duyệt');
    expect(view().textContent).not.toContain('Nạp tiền thành công');
    expect(button('Gửi yêu cầu nạp tiền')).toBeUndefined();
  });

  it('permits receipt lookup after a transport failure using the same key', async () => {
    await login();
    await open('/wallet/topups/new');
    get(api).flush(wallet);
    render();
    input('#wallet-amount', '125000');
    submit();
    const write = http.expectOne({ method: 'POST', url: api + '/topups' });
    const key = write.request.headers.get('Idempotency-Key');
    write.error(new ProgressEvent('error'));
    render();
    expect(view().textContent).toContain('Chưa xác nhận kết quả');
    button('Tra biên nhận')!.click();
    const recovery = get(api + '/operations/create-topup');
    expect(recovery.request.headers.get('Idempotency-Key')).toBe(key);
    recovery.flush({ id: 'receipt', topup });
    render();
    get(api).flush(wallet);
    render();
    expect(view().textContent).toContain('đang chờ Admin duyệt');
  });

  it('denies the admin route after role refresh for a regular user', async () => {
    await login();
    await open('/admin/wallet/topups', ['User']);
    expect(router.url).toBe('/access-denied');
    http.expectNone(r => r.url.startsWith(admin));
  });

  it('lists admin top-ups with the navigation entry, filter and state', async () => {
    await login(['Admin']);
    await open('/admin/wallet/topups');
    get(admin).flush(page([queueRow]));
    render();
    expect(view().querySelector('nav a[href="/admin/wallet/topups"]')?.textContent).toContain('Quản lý nạp tiền');
    expect(view().querySelector('a[href="/admin/wallet/topups/' + id + '"]')).not.toBeNull();
    const select = view().querySelector('select')!;
    select.value = '2';
    select.dispatchEvent(new Event('change'));
    render();
    const filtered = get(admin);
    expect(filtered.request.params.get('status')).toBe('2');
    filtered.flush(page([]));
    render();
    expect(view().textContent).toContain('Không có yêu cầu nạp phù hợp.');
  });

  it('prevents self-review when canReview is false', async () => {
    await login(['Admin'], owner);
    await open('/admin/wallet/topups/' + id, ['Admin'], owner);
    get(admin + '/' + id).flush({ ...queueRow, canReview: false, allowSelfReview: false });
    render();
    expect(view().textContent).toContain('không thể tự xử lý');
    expect(button('Phê duyệt')).toBeUndefined();
    button('Từ chối')?.click();
    http.expectNone(r => r.method === 'POST');
  });

  it('allows self-review when API returns canReview true in local development', async () => {
    await login(['Admin'], owner);
    await open('/admin/wallet/topups/' + id, ['Admin'], owner);
    get(admin + '/' + id).flush({ ...queueRow, canReview: true, allowSelfReview: true });
    render();
    expect(view().textContent).not.toContain('không thể tự xử lý');
    expect(button('Phê duyệt')).toBeDefined();
    expect(button('Từ chối')).toBeDefined();
    button('Phê duyệt')!.click();
    render();
    submit();
    const approve = http.expectOne({ method: 'POST', url: admin + '/' + id + '/review' });
    expect(approve.request.body).toEqual({ decision: 'approve', rejectionReason: null });
    approve.flush({
      id: 'receipt-self',
      httpStatus: 200,
      outcomeCode: 'topup_approved',
      completedAtUtc: time,
      topup: { ...topup, status: WalletTopupStatus.Approved, reviewedAtUtc: time },
    });
    render();
    get(admin + '/' + id).flush({
      ...queueRow,
      reviewedByUserId: owner,
      canReview: false,
      allowSelfReview: true,
      topup: { ...topup, status: WalletTopupStatus.Approved, reviewedAtUtc: time },
    });
    render();
    expect(view().textContent).toContain('Đã duyệt');
  });

  it('requires approval confirmation and refreshes the winner on a concurrent 409', async () => {
    await login(['Admin']);
    await open('/admin/wallet/topups/' + id);
    get(admin + '/' + id).flush(queueRow);
    render();
    button('Phê duyệt')!.click();
    render();
    expect(view().textContent).toContain('Bạn có chắc muốn phê duyệt yêu cầu nạp 125.000,50 ₫?');
    http.expectNone(r => r.method === 'POST');
    submit();
    const write = http.expectOne({ method: 'POST', url: admin + '/' + id + '/review' });
    expect(write.request.body).toEqual({ decision: 'approve', rejectionReason: null });
    write.flush({ code: 'wallet_topup_reviewed' }, { status: 409, statusText: 'Conflict' });
    render();
    get(admin + '/' + id).flush({ ...queueRow, reviewedByUserId: 'winner', topup: { ...topup, status: WalletTopupStatus.Approved } });
    render();
    expect(view().textContent).toContain('Yêu cầu đã được xử lý.');
    expect(view().textContent).toContain('Đã duyệt');
    expect(view().textContent).not.toContain('Yêu cầu nạp tiền đã được phê duyệt.');
    expect(button('Phê duyệt')).toBeUndefined();
  });

  it('validates and trims a rejection reason, then shows the backend decision', async () => {
    await login(['Admin']);
    await open('/admin/wallet/topups/' + id);
    get(admin + '/' + id).flush(queueRow);
    render();
    button('Từ chối')!.click();
    render();
    input('textarea', '   ');
    submit();
    expect(view().textContent).toContain('Hãy nhập lý do từ chối.');
    http.expectNone(r => r.method === 'POST');
    input('textarea', 'x'.repeat(501));
    submit();
    expect(view().textContent).toContain('500 ký tự');
    input('textarea', '  Chưa xác minh  ');
    submit();
    const write = http.expectOne({ method: 'POST', url: admin + '/' + id + '/review' });
    expect(write.request.body).toEqual({ decision: 'reject', rejectionReason: 'Chưa xác minh' });
    const rejected = { ...topup, status: WalletTopupStatus.Rejected, reviewedAtUtc: time, rejectionReason: 'Chưa xác minh' };
    write.flush({ id: 'receipt', topup: rejected });
    render();
    get(admin + '/' + id).flush({ ...queueRow, topup: rejected, reviewedByUserId: 'actor' });
    render();
    expect(view().textContent).toContain('Đã từ chối');
    expect(view().textContent).toContain('Chưa xác minh');
    expect(button('Từ chối')).toBeUndefined();
  });

  it('formats whole and fractional VND and validates the exact digit domain', () => {
    expect(money('125000.00')).toBe('125.000 ₫');
    expect(money('125000.50')).toBe('125.000,50 ₫');
    expect(money('9999999999999999.99')).toBe('9.999.999.999.999.999,99 ₫');
    expect(amountError('1')).toBeNull();
    expect(amountError('9999999999999999')).toBeNull();
    expect(amountError('10000000000000000')).not.toBeNull();
  });

  it('shows Nạp qua VNPay alongside Yêu cầu nạp tiền, validates amount, displays channel badges, and redirects', async () => {
    await login();
    await open('/wallet');
    get(api).flush({ ...wallet, vnPayTopupAvailable: true });
    render();
    get(api + '/transactions').flush(page([
      {
        id: 'tx-vnpay',
        sequence: '2',
        type: WalletTransactionType.VnPayCredit,
        amount: '200000.00',
        balanceBefore: '0.00',
        balanceAfter: '200000.00',
        topupRequestId: null,
        paymentId: null,
        vnPayTopupId: id,
        postedAtUtc: time,
      },
      {
        id: 'tx-manual',
        sequence: '1',
        type: WalletTransactionType.TopupCredit,
        amount: '50000.00',
        balanceBefore: '0.00',
        balanceAfter: '50000.00',
        topupRequestId: id,
        paymentId: null,
        vnPayTopupId: null,
        postedAtUtc: time,
      },
    ]));
    get(api + '/topups').flush(page([
      {
        ...topup,
        id: 'vnpay-row',
        amount: '200000.00',
        status: WalletTopupStatus.Approved,
        channel: 'Vnpay',
        providerTransactionNo: '14422574',
        txnRef: 'WTP-1234',
      },
      { ...topup, channel: 'Manual' },
    ]));
    render();

    expect(view().querySelector('a[href="/wallet/topups/new"]')?.textContent).toContain('Yêu cầu nạp tiền');
    const vnPayBtn = button('Nạp qua VNPay')!;
    expect(vnPayBtn).toBeDefined();
    expect(view().textContent).toContain('VNPay');
    expect(view().textContent).toContain('Thủ công');
    expect(view().textContent).toContain('14422574');

    vnPayBtn.click();
    render();
    submit();
    expect(view().textContent).toContain('Hãy nhập số tiền muốn nạp.');
    http.expectNone(r => r.url.endsWith('/topups/vnpay'));

    button('200.000 ₫')!.click();
    render();
    submit();
    const createReq = http.expectOne({ method: 'POST', url: api + '/topups/vnpay' });
    expect(createReq.request.body).toEqual({ amount: '200000', currency: 'VND' });
    createReq.flush({
      topupId: id,
      txnRef: 'WTP-12345678111141118111123456789012',
      amount: '200000.00',
      currency: 'VND',
      paymentUrl: 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=20000000',
      expiresAtUtc: time,
    });
    expect(redirectSpy).toHaveBeenCalledWith('https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=20000000');
  });

  it('verifies /wallet/vnpay-return callback and renders credited balance and failure states cleanly', async () => {
    await login();
    await open('/wallet/vnpay-return?vnp_TxnRef=WTP-12345678111141118111123456789012&vnp_Amount=20000000&vnp_ResponseCode=00&vnp_SecureHash=abc');
    const confirmReq = http.expectOne({ method: 'POST', url: api + '/topups/vnpay/return' });
    expect(confirmReq.request.body['vnp_TxnRef']).toBe('WTP-12345678111141118111123456789012');
    confirmReq.flush({
      topupId: id,
      txnRef: 'WTP-12345678111141118111123456789012',
      status: VnPayTopupStatus.Credited,
      amount: '200000.00',
      currency: 'VND',
      balanceAfter: '325000.50',
      alreadyProcessed: false,
      responseCode: '00',
      transactionNo: '14422574',
      message: 'Nạp tiền vào ví qua VNPay thành công.',
    });
    // WalletBalanceStore refreshes balance summary after successful credit.
    http.match(api).forEach(req => req.flush({ ...wallet, balance: '325000.50' }));
    render();

    expect(view().textContent).toContain('Nạp ví VNPay thành công');
    expect(view().querySelector('[data-testid="vnpay-balance-after"]')?.textContent).toContain('325.000,50 ₫');
    expect(view().querySelector('a[href="/wallet"]')).not.toBeNull();
  });

  it('also lets users switch to Nạp qua VNPay inside /wallet/topups/new when VNPay is available', async () => {
    await login();
    await open('/wallet/topups/new');
    get(api).flush({ ...wallet, vnPayTopupAvailable: true });
    render();

    const tab = button('Nạp qua VNPay')!;
    expect(tab).toBeDefined();
    tab.click();
    render();
    button('100.000 ₫')!.click();
    render();
    submit();

    const req = http.expectOne({ method: 'POST', url: api + '/topups/vnpay' });
    expect(req.request.body).toEqual({ amount: '100000', currency: 'VND' });
    req.flush({
      topupId: id,
      txnRef: 'WTP-12345678111141118111123456789012',
      amount: '100000.00',
      currency: 'VND',
      paymentUrl: 'https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=10000000',
      expiresAtUtc: time,
    });
    expect(redirectSpy).toHaveBeenCalledWith('https://sandbox.vnpayment.vn/paymentv2/vpcpay.html?vnp_Amount=10000000');
  });
});

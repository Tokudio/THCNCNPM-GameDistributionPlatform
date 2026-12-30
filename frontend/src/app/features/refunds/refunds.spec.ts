import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom, of } from 'rxjs';
import { HubConnectionState } from '@microsoft/signalr';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { Page } from '../../core/models/game-store.models';
import { OrderStatus, OrderSummary, PaymentMethod, PaymentStatus } from '../../core/models/order.models';
import { RefundRequest, RefundRequestStatus } from '../../core/models/refund.models';
import { WalletTransactionType } from '../../core/models/wallet.models';
import { OwnedGamesStore } from '../../core/services/owned-games-store';
import { AdminPendingStore } from '../../core/services/admin-pending.store';
import { NotificationApiService } from '../../core/services/notification-api.service';
import { SUPPORT_HUB_FACTORY } from '../../core/services/support-chat.service';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { transactionLabel } from '../wallet/wallet-presentation';

const eligibleOrderId = '11111111-1111-4111-8111-111111111111';
const expiredOrderId = '22222222-2222-4222-8222-222222222222';
const refundedOrderId = '33333333-3333-4333-8333-333333333333';
const rejectedOrderId = '44444444-4444-4444-8444-444444444444';
const refundId = '99999999-9999-4999-8999-999999999999';

const orderSamples: OrderSummary[] = [
  {
    id: eligibleOrderId,
    orderCode: 'ORD-ELIGIBLE-01',
    status: OrderStatus.Paid,
    currency: 'VND',
    createdAt: '2026-12-23T01:00:00Z',
    paidAt: '2026-12-23T01:01:00Z',
    originalAmount: '250000.00',
    discountAmount: '0.00',
    totalAmount: '250000.00',
    paymentStatus: PaymentStatus.Succeeded,
    paymentMethod: PaymentMethod.Wallet,
    gameId: 'aaaa1111-1111-4111-8111-111111111111',
    gameTitle: 'Cyber Tactics',
    coverImageUrl: null,
    canRequestRefund: true,
    refundIneligibleReason: null,
    refundStatus: null,
    refundAdminNote: null,
  },
  {
    id: expiredOrderId,
    orderCode: 'ORD-EXPIRED-02',
    status: OrderStatus.Paid,
    currency: 'VND',
    createdAt: '2026-12-18T01:00:00Z',
    paidAt: '2026-12-18T01:01:00Z',
    originalAmount: '180000.00',
    discountAmount: '0.00',
    totalAmount: '180000.00',
    paymentStatus: PaymentStatus.Succeeded,
    paymentMethod: PaymentMethod.VnPay,
    gameId: 'aaaa2222-2222-4222-8222-222222222222',
    gameTitle: 'Old Quest',
    coverImageUrl: null,
    canRequestRefund: false,
    refundIneligibleReason: 'Quá hạn hoàn tiền (2 ngày)',
    refundStatus: null,
    refundAdminNote: null,
  },
  {
    id: refundedOrderId,
    orderCode: 'ORD-REFUNDED-03',
    status: OrderStatus.Refunded,
    currency: 'VND',
    createdAt: '2026-12-22T08:00:00Z',
    paidAt: '2026-12-22T08:01:00Z',
    originalAmount: '300000.00',
    discountAmount: '0.00',
    totalAmount: '300000.00',
    paymentStatus: PaymentStatus.Succeeded,
    paymentMethod: PaymentMethod.Wallet,
    gameId: 'aaaa3333-3333-4333-8333-333333333333',
    gameTitle: 'Void Runner',
    coverImageUrl: null,
    canRequestRefund: false,
    refundIneligibleReason: null,
    refundStatus: 'Approved',
    refundAdminNote: 'Đã hoàn về Ví.',
  },
  {
    id: rejectedOrderId,
    orderCode: 'ORD-REJECTED-04',
    status: OrderStatus.Paid,
    currency: 'VND',
    createdAt: '2026-12-22T10:00:00Z',
    paidAt: '2026-12-22T10:01:00Z',
    originalAmount: '150000.00',
    discountAmount: '0.00',
    totalAmount: '150000.00',
    paymentStatus: PaymentStatus.Succeeded,
    paymentMethod: PaymentMethod.Wallet,
    gameId: 'aaaa4444-4444-4444-8444-444444444444',
    gameTitle: 'Iron Keep',
    coverImageUrl: null,
    canRequestRefund: false,
    refundIneligibleReason: null,
    refundStatus: 'Rejected',
    refundAdminNote: 'Không đáp ứng chính sách.',
  },
];

const sampleAdminRefund: RefundRequest = {
  id: refundId,
  orderId: eligibleOrderId,
  orderCode: 'ORD-ELIGIBLE-01',
  userId: 'user-1',
  userDisplayName: 'Người Chơi A',
  userEmail: 'player@example.test',
  gameId: 'aaaa1111-1111-4111-8111-111111111111',
  gameTitle: 'Cyber Tactics',
  coverImageUrl: null,
  amount: '250000.00',
  currency: 'VND',
  reason: 'Trò chơi không tương thích với máy tính của tôi.',
  status: RefundRequestStatus.Pending,
  adminNote: null,
  reviewedByAdminId: null,
  reviewedAt: null,
  purchasedAt: '2026-12-23T01:01:00Z',
  createdAt: '2026-12-23T03:00:00Z',
  updatedAt: '2026-12-23T03:00:00Z',
};

describe('Game Refund Request UI flows', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let auth: AuthService;
  let walletRefreshSpy: ReturnType<typeof vi.fn>;
  let ownedRefreshSpy: ReturnType<typeof vi.fn>;

  const view = () => harness.routeNativeElement!;
  const render = () => { TestBed.tick(); harness.detectChanges(); };

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    walletRefreshSpy = vi.fn();
    ownedRefreshSpy = vi.fn();

    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        {
          provide: WalletBalanceStore,
          useValue: {
            summary: () => null,
            ensureLoaded: () => undefined,
            refresh: walletRefreshSpy,
            setSummary: () => undefined,
          },
        },
        {
          provide: OwnedGamesStore,
          useValue: {
            ensureLoaded: () => undefined,
            refreshIfLoaded: ownedRefreshSpy,
            isOwned: () => false,
          },
        },
        {
          provide: AdminPendingStore,
          useValue: {
            counts: () => ({ pendingTopupsCount: 0, pendingRefundsCount: 0, openSupportConversationsCount: 0 }),
            refresh: () => undefined,
            setCounts: () => undefined,
          },
        },
        {
          provide: NotificationApiService,
          useValue: { unreadCount: () => of({ count: 0 }), list: () => of({ items: [], nextCursor: null }) },
        },
        {
          provide: SUPPORT_HUB_FACTORY,
          useValue: () => ({
            state: HubConnectionState.Disconnected,
            start: () => Promise.resolve(),
            stop: () => Promise.resolve(),
            on: () => undefined,
            onreconnecting: () => undefined,
            onreconnected: () => undefined,
            onclose: () => undefined,
          }),
        },
      ],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
    localStorage.clear();
  });

  async function loginAs(roles: string[]) {
    const done = firstValueFrom(auth.login({ email: 'tester@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'refund.test.token',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 120_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({
      id: 'user-1',
      displayName: 'Test User',
      email: 'tester@example.test',
      roles,
    });
    await done;
  }

  it('maps RefundCredit wallet transaction type to Vietnamese label', () => {
    expect(transactionLabel(WalletTransactionType.RefundCredit)).toBe('Hoàn tiền trò chơi');
  });

  it('renders refund eligibility badges, validates reason length, and submits refund request on /orders', async () => {
    await loginAs(['User']);
    harness = await RouterTestingHarness.create('/orders');
    render();

    const page: Page<OrderSummary> = {
      pageNumber: 1,
      pageSize: 10,
      totalCount: orderSamples.length,
      totalPages: 1,
      items: orderSamples,
    };
    http.expectOne(r => r.url === '/api/v1/orders/my').flush(page);
    render();

    // Syncs wallet & owned games because one order is already Refunded.
    expect(walletRefreshSpy).toHaveBeenCalledTimes(1);
    expect(ownedRefreshSpy).toHaveBeenCalledTimes(1);

    expect(view().textContent).toContain('Quá hạn hoàn tiền (2 ngày)');
    expect(view().textContent).toContain('Đã hoàn tiền về Ví');
    expect(view().textContent).toContain('Từ chối hoàn tiền');
    expect(view().textContent).toContain('Không đáp ứng chính sách.');

    const refundButtons = [...view().querySelectorAll<HTMLButtonElement>('.button-refund')];
    expect(refundButtons.length).toBe(1);
    refundButtons[0].click();
    render();

    const modal = view().querySelector('.refund-modal');
    expect(modal).not.toBeNull();
    expect(modal!.textContent).toContain('ORD-ELIGIBLE-01');
    expect(modal!.textContent).toContain('Ví GameVault');

    // Submit with too-short reason -> validation error, no HTTP request.
    const textarea = modal!.querySelector<HTMLTextAreaElement>('#refund-reason-input')!;
    textarea.value = 'Ngắn quá';
    textarea.dispatchEvent(new Event('input'));
    render();

    const submitBtn = [...modal!.querySelectorAll<HTMLButtonElement>('button')]
      .find(b => b.textContent?.includes('Gửi yêu cầu hoàn tiền'))!;
    submitBtn.click();
    render();
    expect(view().querySelector('.modal-error')?.textContent).toContain('ít nhất 10 ký tự');

    // Valid reason -> POST /api/v1/orders/{id}/refund-requests
    textarea.value = 'Trò chơi bị lỗi không vào được màn hình chính.';
    textarea.dispatchEvent(new Event('input'));
    render();
    submitBtn.click();
    render();

    const postReq = http.expectOne(`/api/v1/orders/${eligibleOrderId}/refund-requests`);
    expect(postReq.request.method).toBe('POST');
    expect(postReq.request.body).toEqual({ reason: 'Trò chơi bị lỗi không vào được màn hình chính.' });
    postReq.flush(sampleAdminRefund);

    // Reloads /orders after successful submission.
    const reloaded = orderSamples.map(item =>
      item.id === eligibleOrderId ? { ...item, canRequestRefund: false, refundStatus: 'Pending' } : item,
    );
    http.expectOne(r => r.url === '/api/v1/orders/my').flush({ ...page, items: reloaded });
    render();

    expect(view().querySelector('.refund-banner')?.textContent).toContain('ORD-ELIGIBLE-01');
    expect(view().textContent).toContain('Chờ duyệt hoàn tiền');
  });

  it('loads /admin/refunds, exposes sidebar link, approves and rejects with note validation', async () => {
    await loginAs(['Admin']);
    const nav = RouterTestingHarness.create('/admin/refunds');
    const meReq = await vi.waitFor(() => http.expectOne(AUTH_API.me));
    meReq.flush({
      id: 'admin-1',
      displayName: 'Admin',
      email: 'admin@example.test',
      roles: ['Admin'],
    });
    harness = await nav;
    render();

    // Sidebar link exists in AdminLayout.
    expect(harness.fixture.nativeElement.querySelector('a[href="/admin/refunds"]')?.textContent).toContain('Hoàn tiền');

    const adminPage: Page<RefundRequest> = {
      pageNumber: 1,
      pageSize: 20,
      totalCount: 1,
      totalPages: 1,
      items: [sampleAdminRefund],
    };
    http.expectOne(r => r.url === '/api/v1/admin/refund-requests' && r.params.get('pageNumber') === '1').flush(adminPage);
    render();

    expect(view().textContent).toContain('Cyber Tactics');
    expect(view().textContent).toContain('ORD-ELIGIBLE-01');
    expect(view().textContent).toContain('Người Chơi A');

    // Clicking reject without note shows client error and sends no request.
    const rejectBtn = view().querySelector<HTMLButtonElement>('.btn-reject')!;
    rejectBtn.click();
    render();
    expect(view().querySelector('.notice.error')?.textContent).toContain('tối thiểu 5 ký tự');

    // Enter note and reject.
    const noteInput = view().querySelector<HTMLInputElement>('.review-box input')!;
    noteInput.value = 'Không hợp lệ theo chính sách.';
    noteInput.dispatchEvent(new Event('input'));
    render();

    rejectBtn.click();
    render();
    const rejectReq = http.expectOne(`/api/v1/admin/refund-requests/${refundId}/reject`);
    expect(rejectReq.request.method).toBe('POST');
    expect(rejectReq.request.body).toEqual({ adminNote: 'Không hợp lệ theo chính sách.' });
    rejectReq.flush({ ...sampleAdminRefund, status: RefundRequestStatus.Rejected, adminNote: 'Không hợp lệ theo chính sách.' });

    http.expectOne(r => r.url === '/api/v1/admin/refund-requests').flush({
      ...adminPage,
      items: [{ ...sampleAdminRefund, status: RefundRequestStatus.Pending }],
    });
    render();

    // Approve request.
    const approveBtn = view().querySelector<HTMLButtonElement>('.btn-approve')!;
    approveBtn.click();
    render();

    const approveReq = http.expectOne(`/api/v1/admin/refund-requests/${refundId}/approve`);
    expect(approveReq.request.method).toBe('POST');
    approveReq.flush({ ...sampleAdminRefund, status: RefundRequestStatus.Approved });

    http.expectOne(r => r.url === '/api/v1/admin/refund-requests').flush({
      ...adminPage,
      items: [{ ...sampleAdminRefund, status: RefundRequestStatus.Approved }],
    });
    render();

    expect(view().querySelector('.notice.success')?.textContent).toContain('Đã duyệt hoàn tiền');
  });
});


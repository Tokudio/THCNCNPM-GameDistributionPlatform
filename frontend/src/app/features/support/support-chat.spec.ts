import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { HubConnectionState } from '@microsoft/signalr';
import { firstValueFrom, of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import {
  SupportConversationDetail,
  SupportConversationStatus,
  SupportConversationSummary,
  SupportMessage,
  SupportSenderRole,
} from '../../core/models/support.models';
import { NotificationApiService } from '../../core/services/notification-api.service';
import { AdminPendingStore } from '../../core/services/admin-pending.store';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { SUPPORT_HUB_FACTORY, SupportHubClient } from '../../core/services/support-chat.service';
import { AdminLayout } from '../admin/admin-layout/admin-layout';
import { AiChatbox } from '../ai/ai-chatbox';
import { StoreFooter } from '../store/components/store-footer/store-footer';
import { StoreHeader } from '../store/components/store-header/store-header';

class FakeSupportHub implements SupportHubClient {
  state: HubConnectionState = HubConnectionState.Disconnected;
  private readonly handlers = new Map<string, (...args: unknown[]) => void>();
  stopCalls = 0;

  async start(): Promise<void> {
    this.state = HubConnectionState.Connected;
  }

  async stop(): Promise<void> {
    this.stopCalls++;
    this.state = HubConnectionState.Disconnected;
  }

  on(methodName: string, callback: (...args: unknown[]) => void): void {
    this.handlers.set(methodName, callback);
  }

  onreconnecting(): void { }
  onreconnected(): void { }
  onclose(): void { }

  emit(event: string, payload: unknown): void {
    this.handlers.get(event)?.(payload);
  }
}

const convId = 'aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa';
const userId = '11111111-1111-4111-8111-111111111111';
const adminId = '22222222-2222-4222-8222-222222222222';

const initialDetail: SupportConversationDetail = {
  id: convId,
  userId,
  status: SupportConversationStatus.Open,
  lastMessagePreview: 'Chào bạn!',
  lastMessageAt: '2026-12-21T10:00:00Z',
  unreadCount: 1,
  userLastReadAt: null,
  adminLastReadAt: '2026-12-21T10:00:00Z',
  hasMoreMessages: false,
  messages: [
    {
      id: 'm1',
      conversationId: convId,
      senderId: adminId,
      senderRole: SupportSenderRole.Admin,
      senderName: 'Vault Admin',
      content: 'Chào bạn!',
      createdAt: '2026-12-21T10:00:00Z',
    },
  ],
};

const adminSummary: SupportConversationSummary = {
  id: convId,
  userId,
  userDisplayName: 'Minh Player',
  userEmail: 'minh@example.test',
  status: SupportConversationStatus.Open,
  lastMessagePreview: 'Cần hỗ trợ thanh toán',
  lastMessageAt: '2026-12-21T10:05:00Z',
  unreadCount: 2,
  userLastReadAt: '2026-12-21T10:05:00Z',
  adminLastReadAt: null,
  createdAt: '2026-12-21T10:00:00Z',
  updatedAt: '2026-12-21T10:05:00Z',
};

describe('Live Support Chat (User & Admin)', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;
  let auth: AuthService;
  let fakeHub: FakeSupportHub;

  const view = () => harness.routeNativeElement!;
  const render = () => { TestBed.tick(); harness.detectChanges(); };

  beforeEach(() => {
    sessionStorage.clear();
    fakeHub = new FakeSupportHub();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: SUPPORT_HUB_FACTORY, useValue: () => fakeHub },
        { provide: NotificationApiService, useValue: { unreadCount: () => of({ count: 0 }) } },
        { provide: WalletBalanceStore, useValue: { summary: () => null, ensureLoaded: () => undefined, refresh: () => undefined, setSummary: () => undefined } },
        { provide: AdminPendingStore, useValue: { counts: () => ({ pendingTopupsCount: 0, pendingRefundsCount: 0, openSupportConversationsCount: 0 }), refresh: () => undefined, setCounts: () => undefined } },
      ],
    });
    auth = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  async function signIn(roles: string[]) {
    const done = firstValueFrom(auth.login({ email: 'user@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'support.fixture.signature',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 120_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({
      id: roles.includes('Admin') ? adminId : userId,
      email: roles.includes('Admin') ? 'admin@example.test' : 'minh@example.test',
      displayName: roles.includes('Admin') ? 'Vault Admin' : 'Minh Player',
      roles,
    });
    await done;
  }

  it('redirects guests from /support to login with returnUrl', async () => {
    harness = await RouterTestingHarness.create('/support');
    render();
    expect(TestBed.inject(Router).url).toBe('/login?returnUrl=%2Fsupport');
  });

  it('loads user conversation, sends a message, and receives realtime Admin reply', async () => {
    await signIn(['User']);
    harness = await RouterTestingHarness.create('/support');
    render();

    http.expectOne(req => req.url === '/api/v1/support/conversation').flush(initialDetail);
    http.expectOne({ method: 'POST', url: '/api/v1/support/conversation/read' }).flush(null, { status: 204, statusText: 'No Content' });
    render();

    expect(view().querySelector('.admin-badge')?.textContent?.trim()).toBe('Admin');
    expect(view().textContent).toContain('Chào bạn!');

    await harness.fixture.whenStable();
    const textarea = view().querySelector<HTMLTextAreaElement>('#support-message-input')!;
    textarea.value = 'Mình cần kiểm tra đơn hàng.';
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    render();

    const shiftEnter = new KeyboardEvent('keydown', { key: 'Enter', shiftKey: true, bubbles: true, cancelable: true });
    textarea.dispatchEvent(shiftEnter);
    expect(shiftEnter.defaultPrevented).toBe(false);
    http.expectNone('/api/v1/support/messages');

    textarea.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    const sendReq = http.expectOne({ method: 'POST', url: '/api/v1/support/messages' });
    expect(sendReq.request.body).toEqual({ content: 'Mình cần kiểm tra đơn hàng.' });
    const sentMsg: SupportMessage = {
      id: 'm2',
      conversationId: convId,
      senderId: userId,
      senderRole: SupportSenderRole.User,
      senderName: 'Minh Player',
      content: 'Mình cần kiểm tra đơn hàng.',
      createdAt: '2026-12-21T10:01:00Z',
    };
    sendReq.flush(sentMsg);
    render();

    // Duplicate SignalR broadcast of same message must not render twice
    fakeHub.emit('ReceiveSupportMessage', sentMsg);
    render();
    expect(view().querySelectorAll('.bubble-row').length).toBe(2);

    // Realtime Admin reply arrives
    fakeHub.emit('ReceiveSupportMessage', {
      id: 'm3',
      conversationId: convId,
      senderId: adminId,
      senderRole: SupportSenderRole.Admin,
      senderName: 'Vault Admin',
      content: 'Admin đã tiếp nhận yêu cầu!',
      createdAt: '2026-12-21T10:02:00Z',
    } satisfies SupportMessage);
    http.expectOne({ method: 'POST', url: '/api/v1/support/conversation/read' }).flush(null, { status: 204, statusText: 'No Content' });
    render();

    expect(view().querySelectorAll('.bubble-row').length).toBe(3);
    expect(view().textContent).toContain('Admin đã tiếp nhận yêu cầu!');
  });

  it('loads Admin Support Inbox, sends reply, toggles Resolved status, and updates realtime unread badge', async () => {
    await signIn(['Admin']);
    const nav = RouterTestingHarness.create('/admin/support');
    const roleCheck = await vi.waitFor(() => http.expectOne(AUTH_API.me));
    roleCheck.flush({ id: adminId, email: 'admin@example.test', displayName: 'Vault Admin', roles: ['Admin'] });
    harness = await nav;
    render();

    const listReq = await vi.waitFor(() => http.expectOne(req => req.url === '/api/v1/admin/support/conversations'));
    listReq.flush({ pageNumber: 1, pageSize: 50, totalCount: 1, totalPages: 1, items: [adminSummary] });
    render();

    const msgsReq = await vi.waitFor(() =>
      http.expectOne(req => req.url === `/api/v1/admin/support/conversations/${convId}/messages`));
    msgsReq.flush({ conversationId: convId, status: SupportConversationStatus.Open, hasMore: false, messages: initialDetail.messages });
    http.expectOne({ method: 'POST', url: `/api/v1/admin/support/conversations/${convId}/read` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();

    expect(view().textContent).toContain('Minh Player');

    // Admin sends reply
    await harness.fixture.whenStable();
    const textarea = view().querySelector<HTMLTextAreaElement>('#admin-reply-input')!;
    textarea.value = 'Đã xử lý xong cho bạn.';
    textarea.dispatchEvent(new Event('input', { bubbles: true }));
    render();

    view().querySelector<HTMLButtonElement>('.composer button[type="submit"]')!.click();
    const replyReq = http.expectOne({ method: 'POST', url: `/api/v1/admin/support/conversations/${convId}/messages` });
    expect(replyReq.request.body).toEqual({ content: 'Đã xử lý xong cho bạn.' });
    replyReq.flush({
      id: 'm-admin-1',
      conversationId: convId,
      senderId: adminId,
      senderRole: SupportSenderRole.Admin,
      senderName: 'Vault Admin',
      content: 'Đã xử lý xong cho bạn.',
      createdAt: '2026-12-21T10:10:00Z',
    });
    render();
    expect(view().textContent).toContain('Đã xử lý xong cho bạn.');

    // Toggle status to Resolved
    const statusButton = [...view().querySelectorAll<HTMLButtonElement>('.thread-actions button')]
      .find(b => b.textContent?.includes('Đánh dấu đã xử lý'))!;
    statusButton.click();
    const patchReq = http.expectOne({ method: 'PATCH', url: `/api/v1/admin/support/conversations/${convId}/status` });
    expect(patchReq.request.body).toEqual({ status: SupportConversationStatus.Resolved });
    patchReq.flush({ ...adminSummary, status: SupportConversationStatus.Resolved, unreadCount: 0 });
    render();
    expect(view().textContent).toContain('Mở lại hội thoại');

    // Realtime ConversationUpdated increments unread badge for another user
    fakeHub.emit('ConversationUpdated', {
      ...adminSummary,
      id: 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb',
      userDisplayName: 'Lan Buyer',
      userEmail: 'lan@example.test',
      unreadCount: 3,
      lastMessageAt: '2026-12-21T10:15:00Z',
    } satisfies SupportConversationSummary);
    render();
    expect(view().textContent).toContain('Lan Buyer');
    expect(view().querySelector('.unread-badge')?.textContent?.trim()).toBe('3');
  });

  it('redirects Admin from /support directly to /admin/support without creating a user conversation', async () => {
    await signIn(['Admin']);
    const nav = RouterTestingHarness.create('/support');
    const roleCheck = await vi.waitFor(() => http.expectOne(AUTH_API.me));
    roleCheck.flush({ id: adminId, email: 'admin@example.test', displayName: 'Vault Admin', roles: ['Admin'] });
    harness = await nav;
    render();

    expect(TestBed.inject(Router).url).toBe('/admin/support');
    http.expectNone('/api/v1/support/conversation');
    const listReq = await vi.waitFor(() => http.expectOne(req => req.url === '/api/v1/admin/support/conversations'));
    listReq.flush({ pageNumber: 1, pageSize: 50, totalCount: 0, totalPages: 0, items: [] });
  });

  it('exposes role-appropriate support links in StoreHeader, StoreFooter, AiChatbox, and AdminLayout', async () => {
    await signIn(['User']);

    const userHeader = TestBed.createComponent(StoreHeader);
    userHeader.detectChanges();
    expect(userHeader.nativeElement.querySelector('a[href="/support"]')?.textContent).toContain('Hỗ trợ');

    const userAi = TestBed.createComponent(AiChatbox);
    userAi.detectChanges();
    expect(userAi.nativeElement.querySelector('a[href="/support"]')?.textContent).toContain('Chat với Admin');

    await signIn(['Admin']);

    const adminHeader = TestBed.createComponent(StoreHeader);
    adminHeader.detectChanges();
    expect(adminHeader.nativeElement.querySelector('a[href="/admin/support"]')?.textContent).toContain('Hỗ trợ');

    const footer = TestBed.createComponent(StoreFooter);
    footer.detectChanges();
    expect(footer.nativeElement.querySelector('a[href="/support"]')?.textContent).toContain('Hỗ trợ');

    const adminAi = TestBed.createComponent(AiChatbox);
    adminAi.detectChanges();
    expect(adminAi.nativeElement.querySelector('a[href="/admin/support"]')?.textContent).toContain('Quản lý hỗ trợ');

    const adminLayout = TestBed.createComponent(AdminLayout);
    adminLayout.detectChanges();
    expect(adminLayout.nativeElement.querySelector('a[href="/admin/support"]')?.textContent).toContain('Hỗ trợ');
  });

  it('auto-selects the conversation specified by conversationId query parameter in Admin Support Inbox', async () => {
    const secondConvId = 'bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb';
    const secondSummary: SupportConversationSummary = {
      ...adminSummary,
      id: secondConvId,
      userDisplayName: 'Lan Buyer',
      userEmail: 'lan@example.test',
      lastMessagePreview: 'Mình cần hỗ trợ hoàn tiền',
      unreadCount: 1,
    };

    await signIn(['Admin']);
    const nav = RouterTestingHarness.create(`/admin/support?conversationId=${secondConvId}`);
    const roleCheck = await vi.waitFor(() => http.expectOne(AUTH_API.me));
    roleCheck.flush({ id: adminId, email: 'admin@example.test', displayName: 'Vault Admin', roles: ['Admin'] });
    harness = await nav;
    render();

    const listReq = await vi.waitFor(() => http.expectOne(req => req.url === '/api/v1/admin/support/conversations'));
    listReq.flush({ pageNumber: 1, pageSize: 50, totalCount: 2, totalPages: 1, items: [adminSummary, secondSummary] });
    render();

    const msgsReq = await vi.waitFor(() =>
      http.expectOne(req => req.url === `/api/v1/admin/support/conversations/${secondConvId}/messages`));
    msgsReq.flush({
      conversationId: secondConvId,
      status: SupportConversationStatus.Open,
      hasMore: false,
      messages: [
        {
          id: 'm-lan-1',
          conversationId: secondConvId,
          senderId: userId,
          senderRole: SupportSenderRole.User,
          senderName: 'Lan Buyer',
          content: 'Mình cần hỗ trợ hoàn tiền',
          createdAt: '2026-12-21T10:06:00Z',
        },
      ],
    });
    http.expectOne({ method: 'POST', url: `/api/v1/admin/support/conversations/${secondConvId}/read` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();

    expect(view().textContent).toContain('Mình cần hỗ trợ hoàn tiền');
  });
});


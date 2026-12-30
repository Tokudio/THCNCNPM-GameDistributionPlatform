import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { HubConnectionState } from '@microsoft/signalr';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { AdminPendingStore } from '../../core/services/admin-pending.store';
import { InAppNotification } from '../../core/services/notification-api.service';
import { SUPPORT_HUB_FACTORY, SupportHubClient } from '../../core/services/support-chat.service';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { StoreHeader } from '../store/components/store-header/store-header';
import { gameArtworkUrl } from '../store/store-presentation';
import { parseNotificationDestination } from './notification-list';

const api = '/api/v1/notifications';
const item: InAppNotification = { id: 'note', type: 0, title: 'Mua game thành công', message: 'Neon Drift đã vào thư viện.',
  targetUrl: '/library/00000000-0000-4000-8000-000000000001', isRead: false, createdAtUtc: '2026-12-14T00:00:00Z', readAtUtc: null };

describe('Notification Center', () => {
  let http: HttpTestingController;
  let auth: AuthService;
  let fixture: ComponentFixture<StoreHeader>;
  let handlers: Map<string, (...args: unknown[]) => void>;
  let fakeHub: SupportHubClient;
  const count = () => http.expectOne({ method: 'GET', url: `${api}/unread-count` });
  const text = (element: HTMLElement) => element.textContent;
  const button = (element: HTMLElement, name: string) => [...element.querySelectorAll('button')]
    .find(candidate => candidate.textContent?.trim() === name)!;
  const list = () => http.expectOne({ method: 'GET', url: api });
  const render = () => { TestBed.tick(); fixture?.detectChanges(); };

  beforeEach(() => {
    sessionStorage.clear();
    handlers = new Map();
    fakeHub = {
      state: HubConnectionState.Disconnected,
      start: async () => { (fakeHub as { state: HubConnectionState }).state = HubConnectionState.Connected; },
      stop: async () => { (fakeHub as { state: HubConnectionState }).state = HubConnectionState.Disconnected; },
      on: (methodName, callback) => { handlers.set(methodName, callback); },
      onreconnecting: () => undefined,
      onreconnected: () => undefined,
      onclose: () => undefined,
    };
    TestBed.configureTestingModule({ providers: [provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])),
      provideHttpClientTesting(),
      { provide: SUPPORT_HUB_FACTORY, useValue: () => fakeHub },
      { provide: AdminPendingStore, useValue: { counts: () => ({ pendingTopupsCount: 0, pendingRefundsCount: 0, openSupportConversationsCount: 0 }), refresh: () => undefined, setCounts: () => undefined } },
      { provide: WalletBalanceStore, useValue: { summary: () => null, ensureLoaded: () => undefined, refresh: () => undefined, setSummary: () => undefined } }] });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => { http.verify(); sessionStorage.clear(); });

  async function login(name = 'owner', roles: string[] = ['User']) {
    const result = firstValueFrom(auth.login({ email: `${name}@example.test`, password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({ accessToken: `${name}.test.signature`, tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 60_000).toISOString() });
    http.expectOne(AUTH_API.me).flush({ id: name, email: `${name}@example.test`, roles, displayName: name });
    await result;
    render();
  }

  function header() {
    fixture = TestBed.createComponent(StoreHeader);
    render();
    return fixture.nativeElement as HTMLElement;
  }

  function toggle(element: HTMLElement) {
    element.querySelector<HTMLButtonElement>('app-notification-bell .bell')!.click();
    render();
  }

  it('shows the bell after login, opens a lazy panel, marks the item, and refreshes unread count', async () => {
    const root = header();
    expect(root.querySelector('app-notification-bell')).toBeNull();
    await login();
    count().flush({ count: 1 });
    render();
    expect(root.querySelector('.bell')?.getAttribute('aria-label')).toContain('1 chưa đọc');
    http.expectNone(api);
    toggle(root);
    expect(text(root)).toContain('Đang tải thông báo');
    const request = list();
    expect(request.request.headers.get('Authorization')).toBe('Bearer owner.test.signature');
    request.flush({ items: [item], nextCursor: null });
    render();
    expect(text(root)).toContain(item.message);
    expect(root.querySelector(`a[href="${item.targetUrl}"]`)).not.toBeNull();
    button(root, 'Đánh dấu đã đọc').click();
    http.expectOne({ method: 'PATCH', url: `${api}/${item.id}/read` }).flush({ ...item, isRead: true, readAtUtc: item.createdAtUtc });
    count().flush({ count: 0 });
    render();
    expect(root.querySelector('.badge')).toBeNull();
    expect(text(root)).toContain('Đã đọc');
    root.querySelector('.bell')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    render();
    expect(root.querySelector('#store-notification-panel')).toBeNull();
    expect(document.activeElement).toBe(root.querySelector('.bell'));
  });

  it('paginates the protected page, preserves the cursor on error, and reloads after mark all', async () => {
    await login();
    const harness = await RouterTestingHarness.create('/notifications');
    TestBed.tick();
    count().flush({ count: 2 });
    list().flush({ items: [{ ...item, targetUrl: '//outside.example/account' }], nextCursor: 'cursor' });
    harness.detectChanges();
    const root = harness.routeNativeElement!;
    expect(root.querySelector('a[href*="outside"]')).toBeNull();
    button(root, 'Tải thêm thông báo').click();
    http.expectOne(`${api}?cursor=cursor`).flush({}, { status: 500, statusText: 'Error' });
    harness.detectChanges();
    expect(text(root)).toContain('Không tải được thông báo');
    button(root, 'Thử lại').click();
    http.expectOne(`${api}?cursor=cursor`).flush({ items: [{ ...item, id: 'older', title: 'Cũ hơn' }], nextCursor: null });
    harness.detectChanges();
    expect(text(root)).toContain('Cũ hơn');
    button(root, 'Đánh dấu tất cả đã đọc').click();
    http.expectOne({ method: 'POST', url: `${api}/read-all` }).flush(null, { status: 204, statusText: 'No Content' });
    count().flush({ count: 0 });
    list().flush({ items: [{ ...item, isRead: true }], nextCursor: null });
    harness.detectChanges();
    expect(text(root)).toContain('Đã đọc');
    expect(button(root, 'Đánh dấu tất cả đã đọc').disabled).toBe(true);
  });

  it('cancels reads from the previous session and renders independent empty state', async () => {
    const root = header();
    await login('first');
    const previousCount = count();
    toggle(root);
    const previousPage = list();
    auth.logout();
    render();
    expect(previousCount.cancelled).toBe(true);
    expect(previousPage.cancelled).toBe(true);
    expect(root.querySelector('app-notification-bell')).toBeNull();
    await login('second');
    count().flush({ count: 0 });
    render();
    toggle(root);
    list().flush({ items: [], nextCursor: null });
    render();
    expect(text(root)).toContain('Bạn chưa có thông báo');
    expect(text(root)).not.toContain(item.message);
  });

  it('blocks mark-all when the API route is unavailable and shows an empty feed after retry', async () => {
    await login();
    const harness = await RouterTestingHarness.create('/notifications');
    TestBed.tick();
    const notFound = { status: 404, statusText: 'Not Found' };
    count().flush(null, notFound);
    list().flush(null, notFound);
    harness.detectChanges();

    const root = harness.routeNativeElement!;
    const markAll = button(root, 'Đánh dấu tất cả đã đọc');
    expect(text(root)).toContain('Không tải được thông báo');
    expect(text(root)).not.toContain('Không cập nhật được thông báo');
    expect(markAll.disabled).toBe(true);
    markAll.click();
    http.expectNone(request => request.method !== 'GET' && request.url.startsWith(api));

    button(root, 'Thử lại').click();
    list().flush({ items: [], nextCursor: null });
    harness.detectChanges();
    expect(text(root)).toContain('Bạn chưa có thông báo');
    expect(text(root)).not.toContain('Không tải được thông báo');
    expect(markAll.disabled).toBe(true);
  });

  it('redirects guests to sign in with the notification return URL', async () => {
    await RouterTestingHarness.create('/notifications');
    const router = TestBed.inject(Router);
    expect(router.url).toContain('/login');
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe('/notifications');
    http.expectNone(request => request.url.startsWith(api));
  });

  it('allows bundled cover paths without broadening external or ambiguous image targets', () => {
    expect(gameArtworkUrl('/store/sample-games/neon-drift.svg')).toBe('/store/sample-games/neon-drift.svg');
    expect(gameArtworkUrl('/store/sample-games/../../outside.svg')).toBeNull();
    expect(gameArtworkUrl('//outside.example/cover.svg')).toBeNull();
    expect(gameArtworkUrl('/store/sample-games/neon-drift.svg\n')).toBeNull();
  });

  it('refreshes Admin bell unread badge via SignalR and routes Admin top-up and support links safely', async () => {
    const topupId = '11111111-1111-4111-8111-111111111111';
    const convId = '22222222-2222-4222-8222-222222222222';
    expect(parseNotificationDestination(`/admin/wallet/topups/${topupId}`)).toEqual({ path: `/admin/wallet/topups/${topupId}` });
    expect(parseNotificationDestination(`/admin/support?conversationId=${convId}`)).toEqual({
      path: '/admin/support',
      queryParams: { conversationId: convId },
    });
    expect(parseNotificationDestination('//evil.test/admin/support')).toBeNull();
    expect(parseNotificationDestination('/admin/support?conversationId=not-a-guid')).toBeNull();

    const root = header();
    await login('admin', ['Admin']);
    count().flush({ count: 0 });
    render();
    expect(root.querySelector('.badge')).toBeNull();

    // Realtime SignalR event refreshes unread badge automatically for signed-in Admin.
    handlers.get('AdminNotificationReceived')?.();
    count().flush({ count: 2 });
    render();
    expect(root.querySelector('.badge')?.textContent?.trim()).toBe('2');

    const topupNote: InAppNotification = {
      id: 'n-topup',
      type: 4,
      title: 'Yêu cầu nạp tiền mới',
      message: 'Nguyễn Văn A vừa gửi yêu cầu nạp 200.000 ₫ cần duyệt.',
      targetUrl: `/admin/wallet/topups/${topupId}`,
      isRead: false,
      createdAtUtc: '2026-12-30T01:00:00Z',
      readAtUtc: null,
    };
    const supportNote: InAppNotification = {
      id: 'n-support',
      type: 5,
      title: 'Tin nhắn hỗ trợ mới',
      message: 'Minh Player vừa gửi tin nhắn hỗ trợ: "Cần hỗ trợ đơn hàng"',
      targetUrl: `/admin/support?conversationId=${convId}`,
      isRead: false,
      createdAtUtc: '2026-12-30T01:01:00Z',
      readAtUtc: null,
    };

    toggle(root);
    list().flush({ items: [supportNote, topupNote], nextCursor: null });
    render();

    const topupLink = root.querySelector<HTMLAnchorElement>(`a[href="/admin/wallet/topups/${topupId}"]`);
    const supportLink = root.querySelector<HTMLAnchorElement>(`a[href="/admin/support?conversationId=${convId}"]`);
    expect(topupLink).not.toBeNull();
    expect(supportLink).not.toBeNull();

    // Clicking the notification link marks it as read and refreshes badge count.
    topupLink!.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
    http.expectOne({ method: 'PATCH', url: `${api}/${topupNote.id}/read` })
      .flush({ ...topupNote, isRead: true, readAtUtc: '2026-12-30T01:02:00Z' });
    count().flush({ count: 1 });
    render();
    expect(root.querySelector('.badge')?.textContent?.trim()).toBe('1');
  });
});

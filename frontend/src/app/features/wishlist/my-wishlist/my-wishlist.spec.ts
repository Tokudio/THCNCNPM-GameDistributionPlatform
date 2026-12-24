import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom } from 'rxjs';
import { routes } from '../../../app.routes';
import { AUTH_API } from '../../../core/auth/auth-api';
import { postLoginUrl } from '../../../core/auth/auth.guards';
import { authInterceptor } from '../../../core/auth/auth.interceptor';
import { AuthService } from '../../../core/auth/auth.service';
import { WishlistItem } from '../../../core/models/wishlist.models';
import { MyWishlist } from './my-wishlist';

const base = '/api/v1/wishlist/my';
const item: WishlistItem = {
  gameId: '10000000-0000-4000-8000-000000000001', addedAt: '2026-12-09T01:00:00Z',
  game: { title: 'Signal Tower', price: '123.45', currency: 'USD', discountPercent: 50,
    coverImageUrl: 'https://assets.example.test/tower.webp' },
};
const unavailable: WishlistItem = {
  gameId: '10000000-0000-4000-8000-000000000002', addedAt: '2026-12-08T01:00:00Z', game: null,
};
const page = (items: WishlistItem[], pageNumber = 1, totalCount = items.length) => ({
  items, pageNumber, pageSize: 12, totalCount, totalPages: Math.ceil(totalCount / 12),
});

describe('My Wishlist', () => {
  let http: HttpTestingController;
  let auth: AuthService;
  let router: Router;
  let harness: RouterTestingHarness;
  const view = () => harness.routeNativeElement!;
  const list = (number = 1) => http.expectOne(`${base}?pageNumber=${number}&pageSize=12`);
  const render = () => { TestBed.tick(); harness.detectChanges(); };
  const button = (text: string) => [...view().querySelectorAll('button')].find(node => node.textContent?.trim() === text)!;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [
      provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
    ] });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    router = TestBed.inject(Router);
  });
  afterEach(() => { http.verify(); sessionStorage.clear(); });

  function signIn(id = 'wishlist-a') {
    const done = firstValueFrom(auth.login({ email: 'wishlist@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: `${id}.fixture.signature`, tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({ id, email: 'wishlist@example.test', displayName: 'Tester', roles: ['User'] });
    return done;
  }

  async function open() {
    await signIn();
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl('/wishlist', MyWishlist);
    render();
  }

  it('guards a direct visit and preserves the internal return URL', async () => {
    harness = await RouterTestingHarness.create('/wishlist?from=store');
    expect(router.url).toMatch(/^\/login\?/);
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe('/wishlist?from=store');
    http.expectNone(req => req.url.startsWith(base));
  });

  it('accepts Wishlist return URLs and rejects malformed, external and non-allowlisted values', () => {
    expect(postLoginUrl(router, '/wishlist?from=store#saved').toString()).toBe('/wishlist?from=store#saved');
    for (const value of ['https://evil.test/wishlist', '//evil.test', 'javascript:alert(1)', '/wishlist/%2F%2Fevil',
      '/wishlist?from=%ZZ', '/wishlist\n', '/another-path']) {
      expect(postLoginUrl(router, value).toString()).toBe('/profile');
    }
  });

  it('shows loading, published summaries and safe unavailable placeholders with Remove', async () => {
    await open();
    expect(view().querySelector('[role="status"]')?.textContent).toContain('Đang tải danh sách yêu thích');
    list().flush(page([item, unavailable]));
    render();
    const opened = view().querySelector(`a[href="/store/games/${item.gameId}"]`)!;
    expect(opened.textContent).toContain('Signal Tower');
    expect(opened.textContent).toContain('61,73 USD');
    expect(opened.textContent).toContain('−50%');
    expect(opened.querySelector('img')).toBeTruthy();
    expect(view().querySelector(`a[href="/store/games/${unavailable.gameId}"]`)).toBeNull();
    expect(view().textContent).toContain('Trò chơi không còn khả dụng');
    expect(view().querySelector('[aria-label="Xóa trò chơi không khả dụng khỏi danh sách yêu thích"]')).not.toBeNull();
  });

  it('shows an error, permits retry and renders the empty state', async () => {
    await open();
    list().flush({}, { status: 503, statusText: 'Unavailable' });
    render();
    expect(view().querySelector('[role="alert"]')).not.toBeNull();
    button('Thử lại').click();
    render();
    list().flush(page([]));
    render();
    expect(view().textContent).toContain('Danh sách yêu thích đang trống');
  });

  it('removes an unavailable item and re-queries the same page', async () => {
    await open();
    list().flush(page([unavailable]));
    render();
    button('Xóa').click();
    http.expectOne({ method: 'DELETE', url: `${base}/${unavailable.gameId}` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();
    list().flush(page([]));
    render();
    expect(view().textContent).toContain('Danh sách yêu thích đang trống');
  });

  it('paginates both ways and corrects the page after deleting its last item', async () => {
    await open();
    list().flush(page([item], 1, 13));
    render();
    expect(button('Trang trước').disabled).toBe(true);
    button('Trang sau').click();
    render();
    list(2).flush(page([unavailable], 2, 13));
    render();
    expect(button('Trang sau').disabled).toBe(true);
    expect(document.activeElement).toBe(view().querySelector('h1'));
    button('Trang trước').click();
    render();
    list().flush(page([item], 1, 13));
    render();
    expect(document.activeElement).toBe(view().querySelector('h1'));
    button('Trang sau').click();
    render();
    list(2).flush(page([unavailable], 2, 13));
    render();
    button('Xóa').click();
    http.expectOne({ method: 'DELETE', url: `${base}/${unavailable.gameId}` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();
    list(2).flush(page([], 2, 12));
    render();
    list().flush(page([item], 1, 12));
    render();
    expect(view().textContent).toContain('Signal Tower');
    expect(view().querySelector('nav[aria-label="Phân trang danh sách yêu thích"]')).toBeNull();
    http.expectNone(req => req.url === base);
  });

  it('discards an old page on logout and never renders user A content in user B session', async () => {
    await open();
    list().flush(page([item]));
    render();
    expect(view().textContent).toContain('Signal Tower');
    const store = view().querySelector('app-wishlist-button')!;
    const remove = store.querySelector('button')!;
    remove.click();
    const pending = http.expectOne({ method: 'DELETE', url: `${base}/${item.gameId}` });
    auth.logout();
    render();
    expect(view().textContent).not.toContain('Signal Tower');
    await signIn('wishlist-b');
    render();
    list().flush(page([unavailable]));
    render();
    if (!pending.cancelled) pending.flush(null, { status: 204, statusText: 'No Content' });
    expect(view().textContent).toContain('Trò chơi không còn khả dụng');
    expect(view().textContent).not.toContain('Signal Tower');
    http.expectNone(req => req.url === base);
  });

  it('discards a list response delivered after the next account authenticates', async () => {
    await open();
    const old = list();
    auth.logout();
    const next = signIn('wishlist-b');
    expect(old.cancelled).toBe(false);
    old.flush(page([item]));
    await next;
    render();
    expect(view().textContent).not.toContain('Signal Tower');
    list().flush(page([unavailable]));
    render();
    expect(view().textContent).toContain('Trò chơi không còn khả dụng');
    expect(view().textContent).not.toContain('Signal Tower');
  });

  it.each([false, true])('focuses a neighboring Remove button after deletion (last row: %s)', async last => {
    const after = { ...item, gameId: '10000000-0000-4000-8000-000000000003', game: { ...item.game!, title: 'After' } };
    await open();
    list().flush(page(last ? [item, after, unavailable] : [item, unavailable, after]));
    render();
    const remove = view().querySelector<HTMLButtonElement>('button[aria-label="Xóa trò chơi không khả dụng khỏi danh sách yêu thích"]')!;
    remove.focus();
    remove.click();
    http.expectOne({ method: 'DELETE', url: `${base}/${unavailable.gameId}` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();
    list().flush(page([item, after]));
    render();
    expect(document.activeElement).toBe(view().querySelector('button[aria-label="Xóa After khỏi danh sách yêu thích"]'));
  });

  it('recovers an empty page 2 with a still-positive count and restores context focus', async () => {
    await open();
    list().flush(page([item], 1, 13));
    render();
    button('Trang sau').focus();
    button('Trang sau').click();
    render();
    list(2).flush(page([], 2, 13));
    render();
    list().flush(page([item], 1, 12));
    render();
    expect(document.activeElement).toBe(view().querySelector('h1'));
    http.expectNone(req => req.url === base);
  });

  it('offers Retry for an inconsistent first page instead of reporting an empty wishlist', async () => {
    await open();
    list().flush(page([], 1, 1));
    render();
    expect(view().textContent).not.toContain('Danh sách yêu thích đang trống');
    expect(view().querySelector('[role="alert"]')).not.toBeNull();
    expect(button('Thử lại')).toBeTruthy();
    http.expectNone(req => req.url === base);
  });

  it('focuses the heading when Remove leaves the wishlist empty', async () => {
    await open();
    list().flush(page([item]));
    render();
    button('Xóa').focus();
    button('Xóa').click();
    http.expectOne({ method: 'DELETE', url: `${base}/${item.gameId}` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();
    list().flush(page([]));
    render();
    expect(view().textContent).toContain('Danh sách yêu thích đang trống');
    expect(document.activeElement).toBe(view().querySelector('h1'));
  });

  it('recovers from a stale count after removing the last item on page 3', async () => {
    await open();
    list().flush(page([item], 1, 25));
    render();
    button('Trang sau').click();
    render();
    list(2).flush(page([item], 2, 25));
    render();
    button('Trang sau').click();
    render();
    list(3).flush(page([unavailable], 3, 25));
    render();
    button('Xóa').focus();
    button('Xóa').click();
    http.expectOne({ method: 'DELETE', url: `${base}/${unavailable.gameId}` })
      .flush(null, { status: 204, statusText: 'No Content' });
    render();
    list(3).flush(page([], 3, 25));
    render();
    list(2).flush(page([item], 2, 24));
    render();
    expect(view().textContent).toContain('Trang 2 / 2');
    expect(document.activeElement).toBe(view().querySelector('h1'));
    http.expectNone(req => req.url === base);
  });

  it('attempts only one page correction and focuses Retry when it is still inconsistent', async () => {
    await open();
    list().flush(page([item], 1, 25));
    render();
    button('Trang sau').click();
    render();
    list(2).flush(page([item], 2, 25));
    render();
    button('Trang sau').focus();
    button('Trang sau').click();
    render();
    list(3).flush(page([], 3, 25));
    render();
    list(2).flush(page([], 2, 25));
    render();
    expect(view().querySelector('[role="alert"]')?.textContent).toContain('đã thay đổi trong lúc tải');
    expect(document.activeElement).toBe(button('Thử lại'));
    render();
    http.expectNone(req => req.url === base);
    button('Thử lại').click();
    render();
    list(3).flush(page([unavailable], 3, 25));
    render();
    expect(document.activeElement).toBe(view().querySelector('h1'));
  });

  it('cancels stale page correction before it can load for a new session', async () => {
    await open();
    list().flush(page([item], 1, 13));
    render();
    button('Trang sau').click();
    render();
    const old = list(2);
    auth.logout();
    const next = signIn('wishlist-b');
    old.flush(page([], 2, 13));
    http.expectNone(req => req.url === base);
    await next;
    render();
    list().flush(page([unavailable]));
    render();
    expect(view().textContent).toContain('Trò chơi không còn khả dụng');
    expect(view().textContent).not.toContain('Signal Tower');
  });

  it('refreshes the visible list on foreground, coalesces requests and keeps keyboard focus', async () => {
    await open();
    list().flush(page([item, unavailable]));
    render();
    const link = view().querySelector<HTMLAnchorElement>(`a[href="/store/games/${item.gameId}"]`)!;
    link.focus();
    const visibility = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('visible');
    try {
      document.dispatchEvent(new Event('visibilitychange'));
      document.dispatchEvent(new Event('visibilitychange'));
      const background = list();
      render();
      expect(document.activeElement).toBe(link);
      background.flush({}, { status: 503, statusText: 'Unavailable' });
      render();
      expect(document.activeElement).toBe(link);
      expect(view().querySelector('[role="status"]')).toBeTruthy();
      expect(button('Thử lại')).toBeTruthy();
      document.dispatchEvent(new Event('visibilitychange'));
      list().flush(page([item]));
      render();
      expect(view().textContent).not.toContain('Trò chơi không còn khả dụng');
      expect(document.activeElement).toBe(link);
      http.expectNone(req => req.url === base);
    } finally {
      visibility.mockRestore();
    }
  });
});

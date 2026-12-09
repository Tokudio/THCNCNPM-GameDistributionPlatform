import { HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { AUTH_API, REQUIRES_AUTH } from '../auth/auth-api';
import { authInterceptor } from '../auth/auth.interceptor';
import { AuthService } from '../auth/auth.service';
import { WishlistStore } from './wishlist-store';
import { WishlistService } from './wishlist.service';

const base = '/api/v1/wishlist/my';
const gameId = '10000000-0000-4000-8000-000000000001';
const otherId = '10000000-0000-4000-8000-000000000002';
const membership = { gameId, addedAt: '2026-12-09T01:00:00Z' };
const itemUrl = `${base}/${gameId}`;

describe('Wishlist HTTP contract and shared state', () => {
  let http: HttpTestingController;
  let auth: AuthService;
  let api: WishlistService;
  let store: WishlistStore;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [
      provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
    ] });
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
    api = TestBed.inject(WishlistService);
    store = TestBed.inject(WishlistStore);
  });
  afterEach(() => { http.verify(); sessionStorage.clear(); });

  function signIn(id = 'account-a', token = 'a.fixture.signature') {
    const done = firstValueFrom(auth.login({ email: 'wishlist@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: token, tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({ id, email: 'wishlist@example.test', displayName: 'Wishlist User', roles: ['User'] });
    return done;
  }

  it('lists with relative API, auth context, paging and the exact string price', async () => {
    await signIn();
    const done = firstValueFrom(api.getMyWishlist());
    const request = http.expectOne(`${base}?pageNumber=1&pageSize=12`);
    expect(request.request.method).toBe('GET');
    expect(request.request.context.get(REQUIRES_AUTH)).toBe(true);
    expect(request.request.headers.get('Authorization')).toBe('Bearer a.fixture.signature');
    const item = { ...membership, game: { title: 'Signal', price: '9999999999999999.99', currency: 'USD',
      discountPercent: 10, coverImageUrl: null } };
    request.flush({ items: [item], totalCount: 1, pageNumber: 1, pageSize: 12, totalPages: 1 });
    expect((await done).items).toEqual([item]);
  });

  it('reads one membership and propagates a missing membership without logging out', async () => {
    await signIn();
    const found = firstValueFrom(api.getMembership(gameId));
    const request = http.expectOne({ method: 'GET', url: itemUrl });
    expect(request.request.context.get(REQUIRES_AUTH)).toBe(true);
    request.flush(membership);
    expect(await found).toEqual(membership);
    const missing = firstValueFrom(api.getMembership(gameId));
    const result = expect(missing).rejects.toMatchObject({ status: 404 });
    http.expectOne(itemUrl).flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    await result;
    expect(auth.hasVerifiedSession()).toBe(true);
  });

  it('deduplicates repeated parameters, excludes empty GUID and partitions more than 50 IDs', async () => {
    const ids = Array.from({ length: 51 }, (_, i) => `10000000-0000-4000-8000-${String(i + 1).padStart(12, '0')}`);
    const done = firstValueFrom(api.getBatchStatus([...ids, gameId, '', 'not-a-guid', '00000000-0000-0000-0000-000000000000']));
    const requests = http.match(req => req.url === `${base}/status`);
    expect(requests.map(req => req.request.params.getAll('gameIds')!.length)).toEqual([50, 1]);
    expect(requests.flatMap(req => req.request.params.getAll('gameIds'))).toEqual(ids);
    for (const [index, request] of requests.entries()) {
      expect(request.request.context.get(REQUIRES_AUTH)).toBe(true);
      request.flush({ savedGameIds: [ids[index * 50]] });
    }
    expect(await done).toEqual({ savedGameIds: [ids[0], ids[50]] });
    expect(await firstValueFrom(api.getBatchStatus(['', '00000000-0000-0000-0000-000000000000'])))
      .toEqual({ savedGameIds: [] });
  });

  it.each([201, 200])('accepts Add status %s and retains the server timestamp', async status => {
    const done = firstValueFrom(api.addWishlist(gameId));
    const request = http.expectOne({ method: 'POST', url: itemUrl });
    expect(request.request.body).toBeNull();
    expect(request.request.context.get(REQUIRES_AUTH)).toBe(true);
    request.flush(membership, { status, statusText: status === 201 ? 'Created' : 'OK' });
    expect(await done).toEqual(membership);
  });

  it('removes via authenticated DELETE with no client owner ID', async () => {
    const done = firstValueFrom(api.removeWishlist(gameId));
    const request = http.expectOne({ method: 'DELETE', url: itemUrl });
    expect(request.request.context.get(REQUIRES_AUTH)).toBe(true);
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 204, statusText: 'No Content' });
    expect(await done).toBeNull();
  });

  it.each([401, 404, 503])('propagates Add HTTP %s without retrying and invalidates auth only on 401', async status => {
    await signIn();
    const done = firstValueFrom(api.addWishlist(gameId));
    const result = expect(done).rejects.toMatchObject({ status });
    http.expectOne(itemUrl).flush({}, { status, statusText: 'Fixture error' });
    await result;
    expect(auth.hasVerifiedSession()).toBe(status !== 401);
    http.expectNone(itemUrl);
  });

  it.each(['account-b', 'account-a'])('isolates late A responses after a new session for %s', async account => {
    await signIn();
    store.loadMembership(gameId).subscribe();
    const old = http.expectOne(itemUrl);
    const epoch = store.session();
    auth.logout();
    expect(store.entry(gameId).membership).toBe('unknown');
    // Reuse the credential in the same-account case to prove isolation does not depend on an ID or token comparison.
    const next = signIn(account, account === 'account-a' ? 'a.fixture.signature' : 'b.fixture.signature');
    expect(store.session()).not.toBe(epoch);
    store.loadMembership(gameId).subscribe();
    http.expectOne(req => req.url === itemUrl).flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    expect(old.cancelled).toBe(false);
    old.flush(membership);
    expect(store.entry(gameId).membership).toBe('not-saved');
    await next;
  });

  it('resets verified membership immediately when a protected request invalidates the session', async () => {
    await signIn();
    store.loadMembership(gameId).subscribe();
    http.expectOne(itemUrl).flush(membership);
    expect(store.entry(gameId).membership).toBe('saved');
    api.getMembership(otherId).subscribe({ error: (error: HttpErrorResponse) => expect(error.status).toBe(401) });
    http.expectOne(`${base}/${otherId}`).flush({}, { status: 401, statusText: 'Unauthorized' });
    expect(store.session()).toBeNull();
    expect(store.entry(gameId).membership).toBe('unknown');
  });

  it('clears verified membership on token expiration', async () => {
    vi.useFakeTimers();
    try {
      await signIn();
      store.loadMembership(gameId).subscribe();
      http.expectOne(itemUrl).flush(membership);
      expect(store.entry(gameId).membership).toBe('saved');
      vi.advanceTimersByTime(60_001);
      expect(store.session()).toBeNull();
      expect(store.entry(gameId).membership).toBe('unknown');
    } finally {
      vi.useRealTimers();
    }
  });

  it.each(['POST', 'DELETE'])('keeps confirmed %s ahead of an older batch and permits a fresh read', async method => {
    await signIn();
    const save = method === 'POST';
    store.loadMembership(gameId).subscribe();
    const initial = http.expectOne(itemUrl);
    if (save) initial.flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    else initial.flush(membership);

    const visible = signal([gameId, otherId]);
    TestBed.runInInjectionContext(() => store.watchVisibleGames(visible));
    TestBed.tick();
    const batch = http.expectOne(req => req.url === `${base}/status`);
    expect(store.entry(gameId).membership).toBe(save ? 'not-saved' : 'saved');
    store.toggle(gameId).subscribe();
    store.loadMembership(gameId).subscribe();
    http.expectNone({ method: 'GET', url: itemUrl });
    const mutation = http.expectOne({ method, url: itemUrl });
    if (save) mutation.flush(membership, { status: 201, statusText: 'Created' });
    else mutation.flush(null, { status: 204, statusText: 'No Content' });

    store.loadMembership(gameId).subscribe();
    const fresh = http.expectOne(itemUrl);
    batch.flush({ savedGameIds: save ? [otherId] : [gameId, otherId] });
    expect(store.entry(gameId).membership).toBe(save ? 'saved' : 'not-saved');
    expect(store.entry(otherId).membership).toBe('saved');
    // Another tab can change the result again after this mutation.
    if (save) fresh.flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    else fresh.flush(membership);
    expect(store.entry(gameId).membership).toBe(save ? 'not-saved' : 'saved');
  });

  it('cancels a batch when visible IDs change and preserves unknown for the departed game', async () => {
    await signIn();
    const visible = signal([gameId]);
    TestBed.runInInjectionContext(() => store.watchVisibleGames(visible));
    TestBed.tick();
    const old = http.expectOne(req => req.url === `${base}/status`);
    visible.set([otherId]);
    TestBed.tick();
    expect(old.cancelled).toBe(true);
    http.expectOne(req => req.url === `${base}/status` && req.params.get('gameIds') === otherId)
      .flush({ savedGameIds: [otherId] });
    expect(store.entry(gameId).membership).toBe('unknown');
    expect(store.entry(otherId).membership).toBe('saved');
  });

  it.each([0, 1])('shares one membership request when subscriber %s leaves before the response', async leaving => {
    await signIn();
    const subscribers = [store.loadMembership(gameId).subscribe(), store.loadMembership(gameId).subscribe()];
    const requests = http.match(itemUrl);
    const request = requests[0];
    subscribers[leaving].unsubscribe();
    const wasCancelled = request.cancelled;
    for (const pending of requests) {
      if (!pending.cancelled) pending.flush(membership);
    }
    expect(requests).toHaveLength(1);
    expect(wasCancelled).toBe(false);
    expect(store.entry(gameId).membership).toBe('saved');
  });

  it('revalidates a cached Saved entry on a visible view revisit', async () => {
    await signIn();
    const visible = signal([gameId]);
    TestBed.runInInjectionContext(() => store.watchVisibleGames(visible));
    TestBed.tick();
    http.expectOne(req => req.url === `${base}/status`).flush({ savedGameIds: [gameId] });
    expect(store.entry(gameId).membership).toBe('saved');
    visible.set([]);
    TestBed.tick();
    visible.set([gameId]);
    TestBed.tick();
    http.expectOne(req => req.url === `${base}/status` && req.params.get('gameIds') === gameId)
      .flush({ savedGameIds: [] });
    expect(store.entry(gameId).membership).toBe('not-saved');
    http.expectNone(req => req.url === `${base}/status`);
  });

  it('shares overlapping batch IDs and keeps results needed after the first view leaves', async () => {
    await signIn();
    const third = '10000000-0000-4000-8000-000000000003';
    const firstView = signal([gameId, otherId]);
    const secondView = signal([otherId, third]);
    TestBed.runInInjectionContext(() => store.watchVisibleGames(firstView));
    TestBed.tick();
    const first = http.expectOne(req => req.url === `${base}/status`);
    expect(first.request.params.getAll('gameIds')).toEqual([gameId, otherId]);

    TestBed.runInInjectionContext(() => store.watchVisibleGames(secondView));
    TestBed.tick();
    const second = http.expectOne(req => req.url === `${base}/status`);
    expect(second.request.params.getAll('gameIds')).toEqual([third]);
    firstView.set([]);
    TestBed.tick();
    expect(first.cancelled).toBe(false);
    first.flush({ savedGameIds: [gameId, otherId] });
    second.flush({ savedGameIds: [] });

    expect(store.entry(gameId).membership).toBe('unknown');
    expect(store.entry(otherId).membership).toBe('saved');
    expect(store.entry(third).membership).toBe('not-saved');
    http.expectNone(req => req.url.startsWith(base));
  });

  it('cleans up a cancelled request with no subscribers and permits another read', async () => {
    await signIn();
    const subscription = store.loadMembership(gameId).subscribe();
    const request = http.expectOne(itemUrl);
    subscription.unsubscribe();
    expect(request.cancelled).toBe(true);
    expect(store.entry(gameId).membership).toBe('unknown');
    store.loadMembership(gameId).subscribe();
    http.expectOne(itemUrl).flush(membership);
    expect(store.entry(gameId).membership).toBe('saved');
  });

  it('cancels an in-flight read on logout and loads fresh for a different account', async () => {
    await signIn();
    store.loadMembership(gameId).subscribe();
    const abandoned = http.expectOne(itemUrl);
    auth.logout();
    TestBed.tick();
    expect(abandoned.cancelled).toBe(true);
    expect(store.entry(gameId).membership).toBe('unknown');
    await signIn('account-b', 'b.fixture.signature');
    store.loadMembership(gameId).subscribe();
    const fresh = http.expectOne(itemUrl);
    expect(fresh.request.headers.get('Authorization')).toBe('Bearer b.fixture.signature');
    fresh.flush(membership);
    expect(store.entry(gameId).membership).toBe('saved');
  });

  it('coalesces foreground refresh, reconciles only visible IDs and stops when signed out', async () => {
    await signIn();
    const visible = signal([gameId]);
    store.rememberPage(store.session()!, [{ gameId: otherId, addedAt: membership.addedAt, game: null }]);
    TestBed.runInInjectionContext(() => store.watchVisibleGames(visible));
    TestBed.runInInjectionContext(() => store.watchVisibleGames(visible));
    TestBed.tick();
    const batch = () => http.expectOne(req => req.url === `${base}/status`);
    batch().flush({ savedGameIds: [] });
    expect(store.entry(gameId).membership).toBe('not-saved');

    const visibility = vi.spyOn(document, 'visibilityState', 'get').mockReturnValue('hidden');
    try {
      document.dispatchEvent(new Event('visibilitychange'));
      http.expectNone(req => req.url.startsWith(base));
      visibility.mockReturnValue('visible');
      document.dispatchEvent(new Event('visibilitychange'));
      document.dispatchEvent(new Event('visibilitychange'));
      const refreshed = batch();
      expect(refreshed.request.params.getAll('gameIds')).toEqual([gameId]);
      refreshed.flush({ savedGameIds: [gameId] });
      expect(store.entry(gameId).membership).toBe('saved');
      expect(store.entry(otherId).membership).toBe('saved');
      TestBed.tick();
      http.expectNone(req => req.url.startsWith(base));
      auth.logout();
      document.dispatchEvent(new Event('visibilitychange'));
      http.expectNone(req => req.url.startsWith(base));
    } finally {
      visibility.mockRestore();
    }
  });

  it.each([
    ['misrouted ProblemDetails', { code: 'route_not_found' }],
    ['missing discriminator', { status: 404 }],
    ['HTML', '<html>Not Found</html>'],
    ['malformed JSON', '{"code":'],
  ])('keeps a %s 404 retryable instead of inferring Not Saved', async (_name, body) => {
    await signIn();
    store.loadMembership(gameId).subscribe();
    http.expectOne(itemUrl).flush(body, { status: 404, statusText: 'Not Found' });
    expect(store.entry(gameId).membership).toBe('error');
    store.loadMembership(gameId).subscribe();
    http.expectOne(itemUrl).flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    expect(store.entry(gameId).membership).toBe('not-saved');
  });

  it('keeps network failure retryable and delegates a membership 401 to auth invalidation', async () => {
    await signIn();
    store.loadMembership(gameId).subscribe();
    http.expectOne(itemUrl).error(new ProgressEvent('error'));
    expect(store.entry(gameId).membership).toBe('error');
    store.loadMembership(gameId).subscribe();
    http.expectOne(itemUrl).flush({ status: 401 }, { status: 401, statusText: 'Unauthorized' });
    expect(auth.hasVerifiedSession()).toBe(false);
    expect(store.entry(gameId).membership).toBe('unknown');
  });
});

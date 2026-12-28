import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom, of } from 'rxjs';
import { App } from '../../app';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { Category, GameDetails, GameSort, GameStatus, MediaType, Page } from '../../core/models/game-store.models';
import { GameStoreService } from '../../core/services/game-store.service';
import { NotificationApiService } from '../../core/services/notification-api.service';
import { ReviewApiService } from '../../core/services/review-api.service';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { StoreHeader } from './components/store-header/store-header';
import { gamePrice } from './store-presentation';

const games = '/api/v1/games';
const categories = '/api/v1/categories';
const wishlist = '/api/v1/wishlist/my';
const category: Category = {
  id: '144d1387-dc08-4c39-99c2-a2665a43b2b8', name: 'Puzzle', slug: 'puzzle',
  description: null, isActive: true, isDefault: false,
};
const game: GameDetails = {
  id: 'c3c8526c-aa76-43e7-8f73-f57aab31e579', title: 'Signal Tower', slug: 'signal-tower',
  price: 459000, currency: 'VND', discountPercent: 25, status: GameStatus.Published,
  coverImageUrl: 'https://assets.example.test/cover.webp', bannerImageUrl: 'https://assets.example.test/banner.webp',
  trailerUrl: 'https://assets.example.test/trailer', description: 'Explore a quiet moon.', createdAt: '2026-11-20T00:00:00Z',
  updatedAt: null, releaseDate: '2026-11-21T00:00:00', developer: 'Signal Studio', publisher: 'New Worlds',
  minimumRequirements: '8 GB RAM', recommendedRequirements: null, categories: [category], media: [
    { id: 'second', mediaUrl: 'https://assets.example.test/second.webp', type: MediaType.Image, displayOrder: 5 },
    { id: 'first', mediaUrl: 'https://assets.example.test/first.webp', type: MediaType.Image, displayOrder: 1 },
    { id: 'video', mediaUrl: 'https://assets.example.test/video', type: MediaType.Video, displayOrder: 0 },
    { id: 'unsafe', mediaUrl: 'javascript:alert(1)', type: MediaType.Video, displayOrder: 1 },
  ],
};
const page = (items: GameDetails[] = [], number = 1, total = items.length): Page<GameDetails> => ({
  items, pageNumber: number, pageSize: 6, totalCount: total, totalPages: Math.ceil(total / 6),
});

describe('Public Store', () => {
  let http: HttpTestingController;
  let router: Router;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [
      provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
      { provide: ReviewApiService, useValue: {
        list: () => of({ items: [], totalPages: 0 }), summary: () => of({ averageRating: 0, totalReviews: 0 }), mine: () => of(null),
      } },
      { provide: NotificationApiService, useValue: { unreadCount: () => of({ count: 0 }) } },
      { provide: WalletBalanceStore, useValue: { summary: () => null, ensureLoaded: () => undefined, refresh: () => undefined, setSummary: () => undefined } },
    ] });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  const view = () => harness.routeNativeElement!;
  const list = () => http.expectOne(req => req.method === 'GET' && req.url === games);
  const detail = (item = game) => http.expectOne(`${games}/${item.id}`);
  const render = () => harness.detectChanges();
  const open = async (url: string) => { harness = await RouterTestingHarness.create(url); };
  const button = (selector: string) => view().querySelector<HTMLButtonElement>(selector)!;

  function enter(selector: string, value: string): void {
    const input = view().querySelector<HTMLInputElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event('input', { bubbles: true }));
    render();
  }

  async function signIn(roles: string[]): Promise<void> {
    const auth = TestBed.inject(AuthService);
    const completion = firstValueFrom(auth.login({ email: 'store@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'store.fixture.signature', tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({ id: 'test-user', email: 'store@example.test', displayName: 'Tester', roles });
    await completion;
  }

  it('uses the public contract, caps page size and preserves decimal(18,2) exactly without attaching a JWT', async () => {
    await signIn(['Admin']);
    const response = firstValueFrom(TestBed.inject(GameStoreService).list({
      page: 2, pageSize: 99, search: 'signal & tower', category: category.id,
      minPrice: '0.01', maxPrice: '9999999999999999.99', sort: GameSort.PriceDesc,
    }));
    const request = list();
    expect(request.request.headers.has('Authorization')).toBe(false);
    expect(Object.fromEntries(request.request.params.keys().map(key => [key, request.request.params.get(key)]))).toEqual({
      pageNumber: '2', pageSize: '50', search: 'signal & tower', categoryId: category.id,
      minPrice: '0.01', maxPrice: '9999999999999999.99', sort: '3',
    });
    const title = 'A quoted "price":123 stays intact';
    request.flush(JSON.stringify(page([{ ...game, title }, { ...game, status: GameStatus.Draft },
      { ...game, status: GameStatus.Archived }], 2, 24)).replace('"price":459000', '"price":9999999999999999.99'));
    expect((await response).items).toEqual([expect.objectContaining({ title, price: '9999999999999999.99' })]);
  });

  it('loads the guest homepage with the newest published hero, reusable cards and active category links', async () => {
    await open('/');
    expect(router.url).toBe('/store');
    expect(view().textContent).toContain('Đang tải trò chơi nổi bật');
    expect(view().textContent).toContain('Đang tải thể loại');
    const rolePlaying = { ...category, id: '7a4d1387-dc08-4c39-99c2-a2665a43b2b8', name: 'RPG', slug: 'rpg' };
    const fixtures = Array.from({ length: 6 }, (_, index) => ({ ...game, id: `${game.id.slice(0, -1)}${index}`,
      title: `Signal Tower ${index + 1}`, price: index === 1 ? 0 : game.price, categories: [rolePlaying, category] }));
    http.expectOne(categories).flush([rolePlaying, category, { ...category, id: 'inactive', name: 'Inactive', isActive: false }]);
    const request = list();
    expect(request.request.params.get('pageSize')).toBe('9');
    request.flush(page(fixtures));
    http.expectNone(`${games}/${fixtures[4].id}`);
    for (const item of fixtures) detail(item).flush(item);
    render();
    expect(view().querySelector('#home-title')?.textContent).toMatch(/Khám phá\s*thế giới trò chơi/);
    expect(view().querySelector('.hero-link')?.getAttribute('aria-label')).toBe('Xem trò chơi nổi bật Signal Tower 1');
    expect(view().querySelector('.hero-link img')?.getAttribute('src')).toBe(game.bannerImageUrl);
    expect(view().querySelector('.hero-link img')?.getAttribute('alt')).toBe('Ảnh minh họa của Signal Tower 1');
    expect(view().querySelectorAll('.featured-grid app-game-card')).toHaveLength(5);
    expect(view().querySelector('.recent-grid h3')?.textContent).toBe('Signal Tower 6');
    expect(view().querySelector('.featured-grid .free')?.textContent).toBe('Miễn phí');
    expect(view().querySelector('.featured-grid .prices')?.textContent).toContain('344.250 ₫');
    expect(view().querySelector('.featured-grid .genres')?.textContent).toBe('Nhập vai (RPG) · Puzzle');
    expect(view().querySelector('.featured-grid .card-link')?.getAttribute('aria-label')).toBe('Xem chi tiết Signal Tower 1');
    expect(button('app-wishlist-button button').getAttribute('aria-label')).toBe('Đăng nhập để lưu Signal Tower 1 vào danh sách yêu thích');
    expect(view().querySelector('#genres a')?.getAttribute('href')).toBe(`/store/games?category=${rolePlaying.id}`);
    expect(view().querySelector('#genres a')?.textContent).toContain('Nhập vai (RPG)');
    expect(view().querySelector(`#genres a[href$="${category.id}"]`)?.textContent).toContain('Puzzle');
    expect(view().textContent).not.toContain('Inactive');
    http.expectNone(AUTH_API.me);
    http.expectNone(req => req.url.startsWith(wishlist));
  });

  it('uses one wishlist batch on Home and keeps the bookmark button beside the detail link', async () => {
    await signIn(['User']);
    await open('/store');
    const second = { ...game, id: 'b3c8526c-aa76-43e7-8f73-f57aab31e579', title: 'Another game' };
    http.expectOne(categories).flush([]);
    list().flush(page([game, second]));
    detail().flush(game);
    detail(second).flush(second);
    render();
    const ownedBatch = await vi.waitFor(() => http.expectOne(req => req.url === '/api/v1/library/my' && req.params.get('pageSize') === '50'));
    ownedBatch.flush({ items: [{ gameId: second.id }], pageNumber: 1, pageSize: 50, totalCount: 1, totalPages: 1 });
    const status = await vi.waitFor(() => http.expectOne(req => req.url === `${wishlist}/status`));
    expect(status.request.params.getAll('gameIds')).toEqual([game.id, second.id]);
    expect(status.request.headers.get('Authorization')).toContain('Bearer ');
    status.flush({ savedGameIds: [game.id] });
    render();
    const cards = view().querySelectorAll('app-game-card');
    const firstCard = cards[0]!;
    const secondCard = cards[1]!;
    expect(firstCard.querySelector('.owned-badge')).toBeNull();
    expect(secondCard.querySelector('.owned-badge')?.textContent?.trim()).toBe('Đã sở hữu');
    expect(firstCard.querySelector('a button')).toBeNull();
    const link = firstCard.querySelector('a')!;
    expect(link.getAttribute('href')).toBe(`/store/games/${game.id}`);
    expect(firstCard.querySelector('button')?.getAttribute('aria-pressed')).toBe('true');
    expect(firstCard.querySelector('button')?.getAttribute('title')).toBe('Xóa khỏi danh sách yêu thích');
    (link as HTMLAnchorElement).click();
    await vi.waitFor(() => expect(router.url).toBe(`/store/games/${game.id}`), { timeout: 5000 });
    detail().flush(game);
    render();
    (await vi.waitFor(() => http.expectOne(`/api/v1/library/my/${game.id}`))).flush({ gameId: game.id, isOwned: true });
    render();
    expect(button('app-wishlist-button button').getAttribute('aria-pressed')).toBe('true');
    (await vi.waitFor(() => http.expectOne(`${wishlist}/${game.id}`)))
      .flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    render();
    expect(button('app-wishlist-button button').getAttribute('aria-pressed')).toBe('false');
    expect(view().querySelector(`a[href="/library/${game.id}"]`)).not.toBeNull();
    http.expectNone(req => req.url.startsWith(wishlist));
  });

  it('cancels the old catalog batch when filters change and keeps results when the new batch fails', async () => {
    const second = { ...game, id: 'b3c8526c-aa76-43e7-8f73-f57aab31e579', title: 'Search result' };
    await signIn(['User']);
    await open('/store/games?page=2');
    http.expectOne(categories).flush([category]);
    list().flush(page([game], 2, 13));
    detail().flush(game);
    render();
    (await vi.waitFor(() => http.expectOne(req => req.url === '/api/v1/library/my' && req.params.get('pageSize') === '50')))
      .flush({ items: [], pageNumber: 1, pageSize: 50, totalCount: 0, totalPages: 0 });
    const batch = await vi.waitFor(() => http.expectOne(req => req.url === `${wishlist}/status`));
    expect(batch.request.params.getAll('gameIds')).toEqual([game.id]);
    await harness.navigateByUrl(`/store/games?search=signal&category=${category.id}&page=2`);
    const next = list();
    expect(next.request.params.get('pageNumber')).toBe('2');
    expect(next.request.params.get('search')).toBe('signal');
    expect(next.request.params.get('categoryId')).toBe(category.id);
    next.flush(page([second], 2, 13));
    detail(second).flush(second);
    render();
    expect(batch.cancelled).toBe(true);
    const newBatch = await vi.waitFor(() => http.expectOne(req => req.url === `${wishlist}/status`));
    expect(newBatch.request.params.getAll('gameIds')).toEqual([second.id]);
    newBatch.flush({}, { status: 503, statusText: 'Unavailable' });
    render();
    expect(view().querySelector('.game-grid h3')?.textContent).toBe('Search result');
    expect(view().querySelector('app-game-card [role="alert"]')?.textContent).toContain('Không thể kiểm tra danh sách yêu thích');
  });

  it('uses cover art after a broken banner and lets the guest retry a failed homepage list', async () => {
    await open('/store');
    http.expectOne(categories).flush({}, { status: 503, statusText: 'Unavailable' });
    list().error(new ProgressEvent('error'));
    render();
    expect(view().querySelector('#featured [role=alert]')?.textContent).toContain('Hãy kiểm tra kết nối mạng');
    expect(view().querySelector('#genres [role=alert]')?.textContent).toContain('Không thể tải nội dung');
    expect(button('#featured button').textContent).toBe('Thử lại');
    expect(button('#genres button').textContent).toBe('Tải lại thể loại');
    button('#genres button').click();
    http.expectOne(categories).flush([]);
    button('#featured button').click();
    list().flush(page([game]));
    detail().flush(game);
    render();
    view().querySelector('.hero-link img')!.dispatchEvent(new Event('error'));
    render();
    expect(view().querySelector('.hero-link img')?.getAttribute('src')).toBe(game.coverImageUrl);
  });

  it('shows a stable empty homepage and decorative fallback with no published games', async () => {
    await open('/store');
    http.expectOne(categories).flush([]);
    list().flush(page());
    render();
    expect(view().textContent).toContain('Chưa có trò chơi nào được phát hành.');
    expect(view().textContent).toContain('Chưa có thể loại nào.');
    expect(view().querySelector('.hero-media img')?.getAttribute('src')).toBe('store/artwork-wide.svg');
    expect(view().querySelector('.hero-media img')?.getAttribute('alt')).toBe('');
    expect(view().querySelector('.hero-link')).toBeNull();
  });

  it('restores catalog filters, sort and page from URL and paginates with the same query', async () => {
    await open(`/store/games?search=signal&category=${category.id}&minPrice=10.01&maxPrice=459000&sort=3&page=2`);
    expect(view().querySelector('.results')?.getAttribute('aria-busy')).toBe('true');
    const request = list();
    expect(request.request.params.get('categoryId')).toBe(category.id);
    expect(request.request.params.get('minPrice')).toBe('10.01');
    expect(request.request.params.get('maxPrice')).toBe('459000');
    expect(request.request.params.get('search')).toBe('signal');
    expect(request.request.params.get('sort')).toBe('3');
    expect(request.request.params.get('pageNumber')).toBe('2');
    http.expectOne(categories).flush([category]);
    request.flush(page([game], 2, 13));
    detail().flush(game);
    render();
    expect(view().querySelector<HTMLInputElement>('.catalog-search input')?.value).toBe('signal');
    expect(view().querySelector('.count')?.textContent?.trim()).toBe('Tìm thấy 13 trò chơi');
    expect(view().querySelector('[aria-current=page]')?.textContent).toBe('2');
    expect(view().querySelector('[aria-current=page]')?.getAttribute('aria-label')).toBe('Trang 2');
    button('[aria-label="Trang sau"]').click();
    const next = await vi.waitFor(list);
    expect(next.request.params.get('pageNumber')).toBe('3');
    expect(next.request.params.get('search')).toBe('signal');
    expect(router.url).toContain('page=3');
    next.flush(page([], 3, 13));
  });

  it('applies search, category and price inputs on page one, then applies sort and clears filters', async () => {
    await open('/store/games?page=2');
    http.expectOne(categories).flush([category]);
    list().flush(page());
    render();
    enter('.catalog-search input', '  signal  ');
    enter('#min-price', '100.01');
    enter('#max-price', '1');
    expect(view().querySelector('#range-error')?.textContent).toContain('Giá thấp nhất không được vượt quá giá cao nhất');
    button('.apply').click();
    http.expectNone(req => req.url === games);
    enter('#max-price', '459000');
    [...view().querySelectorAll('fieldset label')].find(label => label.textContent?.includes(category.name))!
      .querySelector('input')!.click();
    button('.apply').click();
    const filtered = await vi.waitFor(list);
    expect(filtered.request.params.get('search')).toBe('signal');
    expect(filtered.request.params.get('categoryId')).toBe(category.id);
    expect(filtered.request.params.get('minPrice')).toBe('100.01');
    expect(filtered.request.params.get('pageNumber')).toBe('1');
    expect(router.url).not.toContain('page=');
    filtered.flush(page());
    render();
    const sort = view().querySelector<HTMLSelectElement>('select')!;
    sort.selectedIndex = 2;
    sort.dispatchEvent(new Event('change', { bubbles: true }));
    const sorted = await vi.waitFor(list);
    expect(sorted.request.params.get('sort')).toBe('2');
    expect(sorted.request.params.get('categoryId')).toBe(category.id);
    sorted.flush(page());
    render();
    expect(view().textContent).toContain('Không tìm thấy trò chơi nào');
    button('.empty button').click();
    const reset = await vi.waitFor(list);
    expect(reset.request.params.get('categoryId')).toBeNull();
    expect(reset.request.params.get('minPrice')).toBeNull();
    expect(router.url).toBe('/store/games');
    reset.flush(page());
  });

  it('cancels stale catalog list and enrichment requests on query changes', async () => {
    await open('/store/games?search=before');
    http.expectOne(categories).flush([]);
    const oldest = list();
    await harness.navigateByUrl('/store/games?search=old');
    expect(oldest.cancelled).toBe(true);
    list().flush(page([game]));
    const pendingDetail = detail();
    await harness.navigateByUrl('/store/games?search=new');
    expect(pendingDetail.cancelled).toBe(true);
    const current = list();
    expect(current.request.params.get('search')).toBe('new');
    current.flush(page());
    render();
    expect(view().textContent).toContain('Không tìm thấy trò chơi nào');
    expect(view().textContent).not.toContain(game.title);
  });

  it('keeps search and sort usable while the price filter has an invalid draft', async () => {
    await open('/store/games?minPrice=10&page=2');
    http.expectOne(categories).flush([]);
    list().flush(page());
    render();

    enter('#min-price', 'invalid');
    const sort = view().querySelector<HTMLSelectElement>('select')!;
    sort.selectedIndex = 2;
    sort.dispatchEvent(new Event('change', { bubbles: true }));
    const sorted = await vi.waitFor(list);
    expect(sorted.request.params.get('sort')).toBe('2');
    expect(sorted.request.params.get('minPrice')).toBe('10');
    expect(sorted.request.params.get('pageNumber')).toBe('1');
    sorted.flush(page());
    render();

    enter('#max-price', '5');
    enter('.catalog-search input', '  signal  ');
    button('.catalog-search button').click();
    const searched = await vi.waitFor(list);
    expect(searched.request.params.get('search')).toBe('signal');
    expect(searched.request.params.get('minPrice')).toBe('10');
    expect(searched.request.params.has('maxPrice')).toBe(false);
    expect(searched.request.params.get('sort')).toBe('2');
    searched.flush(page());
  });

  it('localizes catalog errors, filters and free cards while retaining API names and links', async () => {
    const action = { ...category, id: '39d1387c-dc08-4c39-99c2-a2665a43b2b8', slug: 'action', name: 'Action' };
    await open('/store/games');
    expect(view().querySelector('.wide-title')?.textContent).toBe('Khám phá tất cả trò chơi');
    expect(view().querySelector('.results [role=status]')?.textContent).toBe('Đang tải trò chơi…');
    expect(view().querySelector<HTMLInputElement>('.catalog-search input')?.placeholder).toBe('Tìm theo tên trò chơi…');
    expect([...view().querySelectorAll('option')].map(option => option.textContent)).toEqual([
      'Mới nhất', 'Tên A–Z', 'Giá tăng dần', 'Giá giảm dần',
    ]);
    http.expectOne(categories).flush({}, { status: 503, statusText: 'Unavailable' });
    list().error(new ProgressEvent('error'));
    render();
    expect(view().querySelector('fieldset [role=alert]')?.textContent).toContain('Không thể tải nội dung');
    expect(view().querySelector('.results [role=alert]')?.textContent).toContain('Hãy kiểm tra kết nối mạng');
    button('fieldset button').click();
    http.expectOne(categories).flush([action, category]);
    button('.results button').click();
    const freeGame = { ...game, price: 0, categories: [action, category] };
    list().flush(page([freeGame]));
    detail().flush(freeGame);
    render();
    expect([...view().querySelectorAll('fieldset label')].map(label => label.textContent?.trim())).toContain('Hành động');
    expect(view().querySelector('.genres')?.textContent).toBe('Hành động · Puzzle');
    expect(view().querySelector('.count')?.textContent?.trim()).toBe('Tìm thấy 1 trò chơi');
    expect(view().querySelector('.prices strong')?.textContent).toBe('Miễn phí');
    expect(view().querySelector('.card-link')?.getAttribute('aria-label')).toBe('Xem chi tiết ' + game.title);
    expect(view().querySelector('.card-link')?.getAttribute('href')).toBe('/store/games/' + game.id);
    expect(button('.wishlist-button').title).toBe('Đăng nhập để lưu ' + game.title + ' vào danh sách yêu thích');
  });

  it('skips duplicate requests for equivalent query parameters and cancels details when leaving the catalog', async () => {
    await open('/store/games');
    http.expectOne(categories).flush([]);
    list().flush(page([game]));
    const pending = detail();
    await harness.navigateByUrl('/store/games?page=1&sort=0');
    http.expectNone(req => req.url === games || req.url === categories || req.url === `${games}/${game.id}`);
    expect(pending.cancelled).toBe(false);

    await harness.navigateByUrl('/login');
    expect(pending.cancelled).toBe(true);
  });

  it('starts at most four metadata requests and starts one queued detail per completion', async () => {
    await open('/store/games');
    http.expectOne(categories).flush([]);
    const records = Array.from({ length: 6 }, (_, index) => ({ ...game, id: `${game.id.slice(0, -1)}${index}` }));
    list().flush(page(records));
    const firstBatch = http.match(req => req.url.startsWith(`${games}/`));
    expect(firstBatch.map(request => request.request.url)).toEqual(records.slice(0, 4).map(item => `${games}/${item.id}`));

    firstBatch[0].flush(records[0]);
    const fifth = detail(records[4]);
    http.expectNone(`${games}/${records[5].id}`);
    firstBatch[1].flush(records[1]);
    const sixth = detail(records[5]);
    await harness.navigateByUrl('/login');
    for (const request of [...firstBatch.slice(2), fifth, sixth]) expect(request.cancelled).toBe(true);
  });

  it('retains the catalog summary after a metadata error and hides a game that became unavailable', async () => {
    const unavailable = { ...game, id: 'a3c8526c-aa76-43e7-8f73-f57aab31e579', title: 'Unavailable game' };
    const healthy = { ...game, id: 'b3c8526c-aa76-43e7-8f73-f57aab31e579', title: 'Another published game' };
    await open('/store/games');
    http.expectOne(categories).flush([category]);
    list().flush(page([game, unavailable, healthy]));
    detail().flush('', { status: 500, statusText: 'Server error' });
    detail(unavailable).flush('', { status: 404, statusText: 'Not Found' });
    detail(healthy).flush(healthy);
    render();

    const titles = [...view().querySelectorAll('.game-grid h3')].map(heading => heading.textContent);
    expect(titles).toEqual([game.title, healthy.title]);
    expect(view().querySelector('[role=alert]')).toBeNull();
  });

  it('shows published details, ordered images, trailer, exact price and a disabled Phase 7 CTA', async () => {
    await open(`/store/games/${game.id}`);
    expect(view().textContent).toContain('Đang tải thông tin trò chơi');
    detail().flush(game);
    render();
    expect(view().querySelector('h1')?.textContent).toBe(game.title);
    expect(view().textContent).toContain('21/11/2026');
    expect(view().textContent).toContain('8 GB RAM');
    expect(view().textContent).not.toContain('Đề nghị');
    expect(view().querySelector('.price')?.textContent).toContain('459.000 ₫');
    expect(view().querySelector('.price')?.textContent).toContain('344.250 ₫');
    expect(button('.buy').disabled).toBe(true);
    expect(view().querySelector('.video-links a')?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(view().querySelectorAll('.video-links a')).toHaveLength(2);
    const third = button('[aria-label="Xem ảnh 3"]');
    third.click();
    render();
    const active = () => view().querySelector('.main-art img')!;
    expect(active().getAttribute('src')).toContain('first.webp');
    expect(third.getAttribute('aria-pressed')).toBe('true');
    active().dispatchEvent(new Event('error'));
    render();
    expect(active().getAttribute('src')).toBe('store/artwork-wide.svg');
  });

  it('treats a missing or unpublished detail as not found, even for an Admin', async () => {
    await signIn(['Admin']);
    await open(`/store/games/${game.id}`);
    const request = detail();
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush({ ...game, status: GameStatus.Archived });
    render();
    expect(view().textContent).toContain('Không tìm thấy trò chơi');
    await harness.navigateByUrl('/store/games/missing');
    http.expectOne(`${games}/missing`).flush('', { status: 404, statusText: 'Not Found' });
    render();
    expect(view().textContent).toContain('Không tìm thấy trò chơi');
  });

  it('isolates detail membership across route IDs and leaves checkout, claim, and Library unchanged', async () => {
    await signIn(['User']);
    await open(`/store/games/${game.id}`);
    detail().flush({ ...game, mockPaymentAvailable: true });
    render();
    const previous = await vi.waitFor(() => http.expectOne(`${wishlist}/${game.id}`));
    http.expectOne(`/api/v1/library/my/${game.id}`).flush({ gameId: game.id, isOwned: true });
    render();
    expect(view().querySelector(`a[href="/library/${game.id}"]`)).not.toBeNull();

    const free = { ...game, id: 'b3c8526c-aa76-43e7-8f73-f57aab31e579', price: 0, mockPaymentAvailable: true };
    await harness.navigateByUrl(`/store/games/${free.id}`);
    detail(free).flush(free);
    render();
    const endpoint = `${wishlist}/${free.id}`;
    const current = await vi.waitFor(() => http.expectOne(endpoint));
    expect(previous.cancelled).toBe(true);
    expect(button('app-wishlist-button button').disabled).toBe(true);
    http.expectOne(`/api/v1/library/my/${free.id}`).flush(
      { code: 'library_game_not_found' }, { status: 404, statusText: 'Not Found' });
    current.flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    render();
    expect(button('.buy').textContent).toContain('Nhận miễn phí');
    button('app-wishlist-button button').click();
    http.expectOne({ method: 'POST', url: endpoint }).flush({ gameId: free.id, addedAt: '2026-12-09T01:00:00Z' });
    render();
    expect(button('app-wishlist-button button').getAttribute('aria-pressed')).toBe('true');
    expect(button('.buy').textContent).toContain('Nhận miễn phí');
    button('app-wishlist-button button').click();
    http.expectOne({ method: 'DELETE', url: endpoint }).flush(null, { status: 204, statusText: 'No Content' });
    render();
    expect(button('app-wishlist-button button').getAttribute('aria-pressed')).toBe('false');
    http.expectNone(req => req.url.startsWith('/api/v1/orders') || req.url.includes('/download'));
  });

  it('uses the game cover when its detail banner fails to load', async () => {
    await open(`/store/games/${game.id}`);
    detail().flush(game);
    render();
    view().querySelector('.main-art img')!.dispatchEvent(new Event('error'));
    render();
    expect(view().querySelector('.main-art img')?.getAttribute('src')).toBe(game.coverImageUrl);
  });

  it('shows placeholder art and no thumbnail controls for a game without media', async () => {
    await open(`/store/games/${game.id}`);
    detail().flush({ ...game, coverImageUrl: null, bannerImageUrl: null, media: [], trailerUrl: null });
    render();
    expect(view().querySelector('.main-art img')?.getAttribute('src')).toBe('store/artwork-wide.svg');
    expect(view().querySelector('.thumbnails')).toBeNull();
    expect(view().querySelector('.video-links')).toBeNull();
  });

  it.each([
    '2026-11-21T00:01:00',
    '2026-11-21T00:01:00Z',
    '2026-11-21T00:01:00+14:00',
    '2026-11-21T23:59:00-10:00',
  ])('preserves the calendar day in a release timestamp %s', async releaseDate => {
    await open(`/store/games/${game.id}`);
    detail().flush({ ...game, releaseDate });
    render();
    expect(view().querySelector('.price-card dl div:last-child dd')?.textContent).toBe('21/11/2026');
  });

  it('gives the compact navigation toggle an accessible name with its visible label hidden', () => {
    const fixture = TestBed.createComponent(StoreHeader);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.menu-button').getAttribute('aria-label')).toBe('Điều hướng');
  });

  it('preserves guest, user and admin navigation and uses the catalog for header search', async () => {
    const fixture = TestBed.createComponent(StoreHeader);
    fixture.detectChanges();
    const header: HTMLElement = fixture.nativeElement;
    const link = (url: string) => header.querySelector(`a[href^="${url}"]`);
    expect(link('/login')?.textContent?.trim()).toBe('Đăng nhập');
    expect(link('/register')?.textContent?.trim()).toBe('Đăng ký');
    expect(link('/admin')).toBeNull();
    await signIn(['User']);
    fixture.detectChanges();
    const toggle = header.querySelector<HTMLButtonElement>('.account-toggle')!;
    const panel = header.querySelector<HTMLElement>('#store-account-actions')!;
    expect(panel.hidden).toBe(true);
    expect(toggle.getAttribute('aria-controls')).toBe(panel.id);
    toggle.click();
    fixture.detectChanges();
    expect(toggle.getAttribute('aria-expanded')).toBe('true');
    expect(panel.hidden).toBe(false);
    expect(link('/profile')).toBeTruthy();
    expect(header.querySelector('.store-nav a[href="/library"]')?.textContent?.trim()).toBe('Thư viện');
    expect(header.querySelector('.wishlist-shortcut')?.getAttribute('href')).toBe('/wishlist');
    expect(panel.querySelector('a[href="/library"]')?.textContent?.trim()).toBe('Thư viện của tôi');
    expect(panel.querySelector('a[href="/wishlist"]')?.textContent?.trim()).toBe('Danh sách yêu thích');
    expect(link('/admin')).toBeNull();
    await signIn(['Admin']);
    fixture.detectChanges();
    expect(panel.hidden).toBe(true);
    expect(link('/admin')?.textContent?.trim()).toBe('Quản trị');
    const search = header.querySelector<HTMLInputElement>('input')!;
    expect(search.placeholder).toBe('Tìm trò chơi…');
    expect(search.getAttribute('aria-label')).toBe('Tìm trò chơi theo tên');
    search.value = '  signal  ';
    header.querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    await vi.waitFor(() => expect(router.url).toBe('/store/games?search=signal'));
  });

  it('dismisses the account disclosure before the compact menu and restores keyboard focus', async () => {
    await signIn(['User']);
    const fixture = TestBed.createComponent(StoreHeader);
    fixture.detectChanges();
    const header: HTMLElement = fixture.nativeElement;
    const mobile = header.querySelector<HTMLButtonElement>('.menu-button')!;
    const account = header.querySelector<HTMLButtonElement>('.account-toggle')!;
    const profile = header.querySelector<HTMLAnchorElement>('a[href="/profile"]')!;
    mobile.click();
    account.click();
    fixture.detectChanges();
    profile.focus();
    profile.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(account.getAttribute('aria-expanded')).toBe('false');
    expect(mobile.getAttribute('aria-expanded')).toBe('true');
    expect(document.activeElement).toBe(account);
    account.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(mobile.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(mobile);
  });

  it('closes the account disclosure on outside interaction and emits the existing logout action', async () => {
    await signIn(['User']);
    const fixture = TestBed.createComponent(StoreHeader);
    const signOut = vi.fn();
    fixture.componentInstance.signOut.subscribe(signOut);
    fixture.detectChanges();
    const header: HTMLElement = fixture.nativeElement;
    const account = header.querySelector<HTMLButtonElement>('.account-toggle')!;
    const profile = header.querySelector<HTMLAnchorElement>('a[href="/profile"]')!;
    const search = header.querySelector<HTMLInputElement>('input[type="search"]')!;
    const logout = header.querySelector<HTMLButtonElement>('.account-sign-out button')!;
    account.click();
    fixture.detectChanges();
    profile.focus();
    search.focus();
    fixture.detectChanges();
    expect(account.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(search);

    account.click();
    fixture.detectChanges();
    profile.focus();
    document.body.click();
    fixture.detectChanges();
    expect(account.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(account);
    expect(signOut).not.toHaveBeenCalled();

    account.click();
    fixture.detectChanges();
    logout.click();
    fixture.detectChanges();
    expect(signOut).toHaveBeenCalledTimes(1);
    expect(account.getAttribute('aria-expanded')).toBe('false');
    expect(document.activeElement).toBe(header.querySelector('.wordmark'));
  });

  it('stops click propagation on sign out above the homepage hero banner without navigating to game details', async () => {
    await signIn(['User']);
    const fixture = TestBed.createComponent(App);
    const host: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();

    await router.navigateByUrl('/store');
    fixture.detectChanges();
    http.expectOne(categories).flush([category]);
    list().flush(page([game]));
    detail().flush(game);
    fixture.detectChanges();
    (await vi.waitFor(() => http.expectOne(req => req.url === '/api/v1/library/my' && req.params.get('pageSize') === '50')))
      .flush({ items: [], pageNumber: 1, pageSize: 50, totalCount: 0, totalPages: 0 });
    (await vi.waitFor(() => http.expectOne(req => req.url === `${wishlist}/status`)))
      .flush({ savedGameIds: [] });
    fixture.detectChanges();

    // Homepage Hero Banner link is rendered on the page
    const heroLink = host.querySelector<HTMLAnchorElement>('.hero-link')!;
    expect(heroLink).not.toBeNull();
    expect(heroLink.getAttribute('href')).toBe(`/store/games/${game.id}`);

    // Open Tài khoản dropdown in StoreHeader
    const accountToggle = host.querySelector<HTMLButtonElement>('.account-toggle')!;
    const accountPanel = host.querySelector<HTMLElement>('#store-account-actions')!;
    const logoutButton = host.querySelector<HTMLButtonElement>('.account-sign-out button')!;
    expect(logoutButton.type).toBe('button');

    accountToggle.click();
    fixture.detectChanges();
    expect(accountToggle.getAttribute('aria-expanded')).toBe('true');
    expect(accountPanel.hidden).toBe(false);

    // Verify click on Đăng xuất does not bubble out of the button and triggers only logout (no hero navigation)
    const bubbledClick = vi.fn();
    host.addEventListener('click', bubbledClick);
    try {
      logoutButton.click();
      fixture.detectChanges();
    } finally {
      host.removeEventListener('click', bubbledClick);
    }

    expect(bubbledClick).not.toHaveBeenCalled();
    expect(TestBed.inject(AuthService).isAuthenticated()).toBe(false);
    expect(TestBed.inject(AuthService).currentUser()).toBeNull();
    expect(host.querySelector('#store-account-actions')).toBeNull();
    expect(router.url).toBe('/store');
    http.expectNone(`${games}/${game.id}`);
  });

  it('rounds discounted minor units precisely at the schema scale and marks free games', () => {
    expect(gamePrice({ price: '0.03', discountPercent: 50, currency: 'VND' }).final).toBe('0,02 ₫');
    expect(gamePrice({ price: '9999999999999999.99', discountPercent: 0, currency: 'VND' }).final)
      .toBe('9.999.999.999.999.999,99 ₫');
    expect(gamePrice({ price: '1', discountPercent: 100, currency: 'VND' })).toMatchObject({ free: true, final: 'Free' });
  });
});

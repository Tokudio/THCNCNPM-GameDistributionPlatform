import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom, of } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { App } from '../../app';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { Category, GameDetails, GameStatus, Page } from '../../core/models/game-store.models';
import { NotificationApiService } from '../../core/services/notification-api.service';
import { WalletBalanceStore } from '../../core/services/wallet-balance-store';
import { StoreFooter } from './components/store-footer/store-footer';
import { StoreHeader } from './components/store-header/store-header';

const rpg: Category = {
  id: '11111111-1111-4111-8111-111111111111',
  name: 'RPG',
  slug: 'rpg',
  description: null,
  isActive: true,
  isDefault: false,
};

function makeGame(index: number, overrides: Partial<GameDetails> = {}): GameDetails {
  const id = `c3c8526c-aa76-43e7-8f73-f57aab31e57${index}`;
  return {
    id,
    title: `Hero Game ${index}`,
    slug: `hero-game-${index}`,
    price: index === 2 ? 0 : 200000,
    currency: 'VND',
    discountPercent: index === 1 ? 25 : 0,
    status: GameStatus.Published,
    coverImageUrl: `https://assets.example.test/cover-${index}.webp`,
    bannerImageUrl: `https://assets.example.test/banner-${index}.webp`,
    trailerUrl: null,
    description: 'Storefront UI test game.',
    createdAt: '2026-12-20T00:00:00Z',
    updatedAt: null,
    releaseDate: '2026-12-20T00:00:00',
    developer: 'Vault Studio',
    publisher: 'GameVault',
    minimumRequirements: null,
    recommendedRequirements: null,
    categories: [rpg],
    media: [],
    ...overrides,
  };
}

function pageOf(items: GameDetails[]): Page<GameDetails> {
  return { items, pageNumber: 1, pageSize: 9, totalCount: items.length, totalPages: 1 };
}

describe('Storefront UI upgrades (Hero slider, GameCard, Header, Footer)', () => {
  let http: HttpTestingController;
  let harness: RouterTestingHarness;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
        { provide: NotificationApiService, useValue: { unreadCount: () => of({ count: 0 }) } },
        { provide: WalletBalanceStore, useValue: { summary: () => null, ensureLoaded: () => undefined, refresh: () => undefined, setSummary: () => undefined } },
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
    sessionStorage.clear();
  });

  async function signIn() {
    const auth = TestBed.inject(AuthService);
    const done = firstValueFrom(auth.login({ email: 'player@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'ui.fixture.signature',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 120_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({
      id: 'player-1',
      email: 'player@example.test',
      displayName: 'Player',
      roles: ['User'],
    });
    await done;
  }

  it('cycles Hero Banner slides via controls, dots, and auto-rotate with pause on hover', async () => {
    vi.useFakeTimers();
    const items = [makeGame(1), makeGame(2), makeGame(3)];
    harness = await RouterTestingHarness.create('/store');
    http.expectOne('/api/v1/categories').flush([rpg]);
    http.expectOne(req => req.url === '/api/v1/games').flush(pageOf(items));
    for (const item of items) http.expectOne(`/api/v1/games/${item.id}`).flush(item);
    harness.detectChanges();

    const view = harness.routeNativeElement!;
    expect(view.querySelector('.hero-overlay strong')?.textContent).toContain('Hero Game 1');
    expect(view.querySelector('.hero-genres')?.textContent).toContain('Nhập vai (RPG)');
    expect(view.querySelector('.hero-discount')?.textContent?.trim()).toBe('-25%');
    expect(view.querySelector('.hero-cta')?.textContent).toContain('Xem chi tiết');

    // Click next arrow -> slide 2 (Free)
    view.querySelector<HTMLButtonElement>('.hero-nav.next')!.click();
    harness.detectChanges();
    expect(view.querySelector('.hero-overlay strong')?.textContent).toContain('Hero Game 2');
    expect(view.querySelector('.hero-price')?.textContent).toContain('MIỄN PHÍ');

    // Click dot 3 -> slide 3
    view.querySelectorAll<HTMLButtonElement>('.hero-dot')[2]!.click();
    harness.detectChanges();
    expect(view.querySelector('.hero-overlay strong')?.textContent).toContain('Hero Game 3');

    // Hover pauses auto-rotation
    const media = view.querySelector<HTMLElement>('.hero-media')!;
    media.dispatchEvent(new Event('mouseenter'));
    vi.advanceTimersByTime(6000);
    harness.detectChanges();
    expect(view.querySelector('.hero-overlay strong')?.textContent).toContain('Hero Game 3');

    // Mouseleave resumes auto-rotation -> wraps back to slide 1
    media.dispatchEvent(new Event('mouseleave'));
    vi.advanceTimersByTime(5600);
    harness.detectChanges();
    expect(view.querySelector('.hero-overlay strong')?.textContent).toContain('Hero Game 1');
  });

  it('places discount badge, owned badge, and inline price+wishlist row cleanly on GameCard', async () => {
    await signIn();
    const items = [makeGame(1), makeGame(2)];
    harness = await RouterTestingHarness.create('/store');
    http.expectOne('/api/v1/categories').flush([rpg]);
    http.expectOne(req => req.url === '/api/v1/games').flush(pageOf(items));
    for (const item of items) http.expectOne(`/api/v1/games/${item.id}`).flush(item);
    harness.detectChanges();

    http.expectOne(req => req.url === '/api/v1/library/my' && req.params.get('pageSize') === '50')
      .flush({ items: [{ gameId: items[0].id }], pageNumber: 1, pageSize: 50, totalCount: 1, totalPages: 1 });
    http.expectOne(req => req.url === '/api/v1/wishlist/my/status').flush({ savedGameIds: [] });
    harness.detectChanges();

    const firstCard = harness.routeNativeElement!.querySelectorAll('app-game-card')[0]!;
    expect(firstCard.querySelector('.discount-badge')?.textContent?.trim()).toBe('-25%');
    expect(firstCard.querySelector('.owned-badge')?.textContent?.trim()).toBe('Đã sở hữu');
    expect(firstCard.querySelector('.card-bottom .prices')).not.toBeNull();
    expect(firstCard.querySelector('.card-bottom app-wishlist-button')).not.toBeNull();
    expect(firstCard.querySelector('a button')).toBeNull();
  });

  it('shows Library nav link and Wishlist shortcut in StoreHeader only when authenticated', async () => {
    const fixture = TestBed.createComponent(StoreHeader);
    fixture.detectChanges();
    const el: HTMLElement = fixture.nativeElement;

    expect(el.querySelector('.store-nav a[href="/library"]')).toBeNull();
    expect(el.querySelector('.wishlist-shortcut')).toBeNull();

    await signIn();
    fixture.detectChanges();

    expect(el.querySelector('.store-nav a[href="/library"]')?.textContent?.trim()).toBe('Thư viện');
    expect(el.querySelector('.wishlist-shortcut')?.getAttribute('href')).toBe('/wishlist');
  });

  it('renders StoreFooter with quick links, VNPay support notice, and mounts it in store layout', async () => {
    const footerFixture = TestBed.createComponent(StoreFooter);
    footerFixture.detectChanges();
    const footerEl: HTMLElement = footerFixture.nativeElement;

    expect(footerEl.querySelector('a[href="/store/games"]')?.textContent).toContain('Cửa hàng');
    expect(footerEl.querySelector('a[href="/library"]')?.textContent).toContain('Thư viện');
    expect(footerEl.querySelector('a[href="/orders"]')?.textContent).toContain('Lịch sử đơn hàng');
    expect(footerEl.textContent).toContain('VNPay');
    expect(footerEl.textContent).toContain('© 2026 GameVault');

    const router = TestBed.inject(Router);
    const appFixture = TestBed.createComponent(App);
    appFixture.detectChanges();
    await router.navigateByUrl('/store');
    http.expectOne('/api/v1/categories').flush([]);
    http.expectOne(req => req.url === '/api/v1/games').flush(pageOf([]));
    appFixture.detectChanges();

    expect(appFixture.nativeElement.querySelector('app-store-footer')).not.toBeNull();
  });
});


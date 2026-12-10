import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { routes } from '../../../app.routes';
import { AUTH_API } from '../../../core/auth/auth-api';
import { authInterceptor } from '../../../core/auth/auth.interceptor';
import { AuthService } from '../../../core/auth/auth.service';
import { WishlistStore } from '../../../core/services/wishlist-store';
import { WishlistButton } from './wishlist-button';

const id = '10000000-0000-4000-8000-000000000001';
const endpoint = `/api/v1/wishlist/my/${id}`;
const saved = { gameId: id, addedAt: '2026-12-09T00:00:00Z' };

describe('Wishlist button', () => {
  let http: HttpTestingController;
  let fixture: ComponentFixture<WishlistButton>;
  let store: WishlistStore;
  const button = (): HTMLButtonElement => fixture.nativeElement.querySelector('button');

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [
      provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
    ] });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(WishlistStore);
    fixture = TestBed.createComponent(WishlistButton);
    fixture.componentRef.setInput('gameId', id);
    fixture.componentRef.setInput('gameTitle', 'Signal Tower');
  });
  afterEach(() => { http.verify(); sessionStorage.clear(); });

  async function login() {
    const done = firstValueFrom(TestBed.inject(AuthService).login({ email: 'button@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'button.fixture.signature', tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({ id: 'button-test', email: 'button@example.test', displayName: 'Tester', roles: ['User'] });
    await done;
  }

  function startMembership() {
    store.loadMembership(id).subscribe();
    fixture.detectChanges();
    return http.expectOne({ method: 'GET', url: endpoint });
  }

  it('sends guests to login with the current internal query and does not submit an Add', async () => {
    const router = TestBed.inject(Router);
    const currentUrl = '/store/games?search=puzzle&page=2';
    vi.spyOn(router, 'url', 'get').mockReturnValue(currentUrl);
    const navigate = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    fixture.detectChanges();
    expect(button().type).toBe('button');
    expect(button().getAttribute('aria-label')).toBe('Sign in to save Signal Tower to your wishlist');
    expect(button().hasAttribute('aria-pressed')).toBe(false);
    button().click();
    expect(router.parseUrl(String(navigate.mock.calls[0][0])).queryParams['returnUrl']).toBe(currentUrl);
    expect(String(navigate.mock.calls[0][0])).toMatch(/^\/login\?/);
    http.expectNone(req => req.url.startsWith('/api/v1/wishlist/'));
  });

  it('distinguishes loading from unsaved and toggles only after confirmed Add and Remove', async () => {
    fixture.componentRef.setInput('vietnamese', true);
    fixture.componentRef.setInput('variant', 'icon');
    await login();
    const read = startMembership();
    expect(button().disabled).toBe(true);
    expect(button().hasAttribute('aria-pressed')).toBe(false);
    expect(button().getAttribute('aria-busy')).toBe('true');
    expect(button().title).toBe('Đang kiểm tra danh sách yêu thích…');
    read.flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(button().getAttribute('aria-pressed')).toBe('false');
    expect(button().getAttribute('aria-label')).toBe('Danh sách yêu thích: Signal Tower');
    expect(button().title).toBe('Thêm vào danh sách yêu thích');
    button().focus();
    expect(document.activeElement).toBe(button());
    button().click();
    button().click();
    fixture.detectChanges();
    expect(button().disabled).toBe(true);
    expect(button().getAttribute('aria-pressed')).toBe('false');
    expect(button().title).toBe('Đang cập nhật danh sách yêu thích…');
    http.expectOne({ method: 'POST', url: endpoint }).flush(saved, { status: 201, statusText: 'Created' });
    fixture.detectChanges();
    expect(button().getAttribute('aria-pressed')).toBe('true');
    expect(button().getAttribute('aria-label')).toBe('Danh sách yêu thích: Signal Tower');
    expect(button().title).toBe('Xóa khỏi danh sách yêu thích');
    button().click();
    http.expectOne({ method: 'DELETE', url: endpoint }).flush(null, { status: 204, statusText: 'No Content' });
    fixture.detectChanges();
    expect(button().getAttribute('aria-pressed')).toBe('false');
  });

  it('announces read errors and retries a single membership request', async () => {
    await login();
    startMembership().flush({}, { status: 500, statusText: 'Error' });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain('Could not check');
    expect(button().getAttribute('aria-label')).toBe('Retry wishlist status for Signal Tower');
    button().click();
    http.expectOne({ method: 'GET', url: endpoint }).flush(saved);
    fixture.detectChanges();
    expect(button().getAttribute('aria-pressed')).toBe('true');
  });

  it('announces a failed mutation, preserves the verified state and can retry', async () => {
    fixture.componentRef.setInput('vietnamese', true);
    await login();
    startMembership().flush({ code: 'wishlist_item_not_found' }, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    button().click();
    http.expectOne({ method: 'POST', url: endpoint })
      .flush({ code: 'wishlist_game_unavailable' }, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(button().getAttribute('aria-pressed')).toBe('false');
    expect(fixture.nativeElement.querySelector('[role="alert"]').textContent).toContain('Trò chơi này không còn lưu được');
    button().click();
    http.expectOne({ method: 'POST', url: endpoint }).flush(saved);
    fixture.detectChanges();
    expect(button().getAttribute('aria-pressed')).toBe('true');
    expect(fixture.nativeElement.querySelector('[role="alert"]')).toBeNull();
  });
});

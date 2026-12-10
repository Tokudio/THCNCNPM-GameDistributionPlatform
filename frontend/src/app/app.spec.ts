import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { App } from './app';
import { routes } from './app.routes';
import { AUTH_API } from './core/auth/auth-api';
import { AuthService } from './core/auth/auth.service';

describe('App', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('should create the app', () => {
    const fixture = TestBed.createComponent(App);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
  });

  it('should render the account navigation for a guest', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('header .brand')?.textContent).toContain('GameVault');
    expect(compiled.querySelector('nav a')?.getAttribute('href')).toBe('/register');
    expect(compiled.querySelector('main router-outlet')).not.toBeNull();
  });

  it('keeps the shared header Vietnamese on Home, Catalog and an untranslated store page', async () => {
    const router = TestBed.inject(Router);
    const http = TestBed.inject(HttpTestingController);
    router.resetConfig(routes);
    const fixture = TestBed.createComponent(App);
    const host: HTMLElement = fixture.nativeElement;
    fixture.detectChanges();
    const finishStoreRequests = () => {
      http.expectOne('/api/v1/categories').flush([]);
      http.expectOne(request => request.url === '/api/v1/games').flush({
        items: [], pageNumber: 1, pageSize: 9, totalCount: 0, totalPages: 0,
      });
      fixture.detectChanges();
    };

    await router.navigateByUrl('/');
    finishStoreRequests();
    expect(host.querySelector('.store-shell')?.getAttribute('lang')).toBe('vi');
    expect(host.querySelector('.skip-link')?.textContent?.trim()).toBe('Đến nội dung chính');
    expect(host.querySelector('.store-nav a')?.textContent?.trim()).toBe('Trang chủ');
    expect(host.querySelector<HTMLAnchorElement>('a[href^="/login"]')?.search).toBe('?returnUrl=%2Fstore');

    await router.navigateByUrl('/store/games');
    finishStoreRequests();
    expect(host.querySelector('.store-shell')?.getAttribute('lang')).toBe('vi');
    expect(host.querySelector('.skip-link')?.textContent?.trim()).toBe('Đến nội dung chính');
    expect(host.querySelector('.store-nav a[href="/store/games"]')?.textContent?.trim()).toBe('Cửa hàng');
    expect(host.querySelector<HTMLAnchorElement>('a[href^="/login"]')?.search).toBe('?returnUrl=%2Fstore%2Fgames');

    const gameId = 'c3c8526c-aa76-43e7-8f73-f57aab31e579';
    await router.navigateByUrl('/store/games/' + gameId);
    http.expectOne('/api/v1/games/' + gameId).flush({}, { status: 404, statusText: 'Not Found' });
    fixture.detectChanges();
    expect(host.querySelector('.store-shell')?.hasAttribute('lang')).toBe(false);
    expect(host.querySelector('.skip-link')?.textContent?.trim()).toBe('Skip to main content');
    expect(host.querySelector('.store-header')?.getAttribute('lang')).toBe('vi');
    expect(host.querySelector('.store-nav a')?.textContent?.trim()).toBe('Trang chủ');
    http.verify();
  });

  it('hides a signed-in view before browser history can cache that document', async () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const auth = TestBed.inject(AuthService);
    const http = TestBed.inject(HttpTestingController);
    const host = fixture.nativeElement as HTMLElement;

    window.dispatchEvent(new PageTransitionEvent('pagehide', { persisted: true }));
    expect(host.hidden).toBe(false);

    const signIn = firstValueFrom(auth.login({ email: 'owner@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'owner.fixture.signature', tokenType: 'Bearer', expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({ id: 'owner', displayName: 'Fixture owner', email: 'owner@example.test', roles: ['User'] });
    await signIn;

    window.dispatchEvent(new PageTransitionEvent('pagehide', { persisted: false }));
    expect(host.hidden).toBe(false);
    window.dispatchEvent(new PageTransitionEvent('pagehide', { persisted: true }));
    expect(host.hidden).toBe(true);
    auth.logout();
    http.verify();
  });
});

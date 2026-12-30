import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { HubConnectionState } from '@microsoft/signalr';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { SUPPORT_HUB_FACTORY } from '../../core/services/support-chat.service';
import { AdminLayout } from './admin-layout/admin-layout';

describe('AdminLayout pending badges', () => {
  let http: HttpTestingController;
  let auth: AuthService;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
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
    http = TestBed.inject(HttpTestingController);
    auth = TestBed.inject(AuthService);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  it('fetches /api/v1/admin/pending-counts and renders non-zero sidebar badges and notification bell', async () => {
    const login = firstValueFrom(auth.login({ email: 'admin@example.test', password: 'Fixture!123' }));
    http.expectOne(AUTH_API.login).flush({
      accessToken: 'badge.fixture.signature',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 60_000).toISOString(),
    });
    http.expectOne(AUTH_API.me).flush({
      id: 'admin-1',
      displayName: 'Admin',
      email: 'admin@example.test',
      roles: ['Admin'],
    });
    await login;

    const fixture = TestBed.createComponent(AdminLayout);
    fixture.detectChanges();

    const pendingReq = http.expectOne('/api/v1/admin/pending-counts');
    expect(pendingReq.request.headers.get('Authorization')).toBe('Bearer badge.fixture.signature');
    pendingReq.flush({
      pendingRefundsCount: 3,
      pendingTopupsCount: 0,
      openSupportConversationsCount: 7,
    });
    http.expectOne('/api/v1/notifications/unread-count').flush({ count: 2 });
    fixture.detectChanges();

    const host = fixture.nativeElement as HTMLElement;
    expect(host.querySelector('a[href="/admin/refunds"] .nav-badge')?.textContent?.trim()).toBe('3');
    expect(host.querySelector('a[href="/admin/wallet/topups"] .nav-badge')).toBeNull();
    expect(host.querySelector('a[href="/admin/support"] .nav-badge')?.textContent?.trim()).toBe('7');
    expect(host.querySelector('app-notification-bell .badge')?.textContent?.trim()).toBe('2');
  });
});


import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { REQUIRES_AUTH } from '../auth/auth-api';
import { authInterceptor } from '../auth/auth.interceptor';
import { AuthService } from '../auth/auth.service';
import { WalletTopupStatus } from '../models/wallet.models';
import { WalletApiService, walletProblem } from './wallet-api.service';

const my = '/api/v1/wallet/my';
const admin = '/api/v1/admin/wallet';
const key = '11111111-1111-4111-8111-111111111111';
const id = '22222222-2222-4222-8222-222222222222';

describe('WalletApiService', () => {
  let service: WalletApiService;
  let server: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [
      provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
      { provide: AuthService, useValue: { getAccessToken: () => 'fixture-only', rejectToken: vi.fn() } },
    ] });
    service = TestBed.inject(WalletApiService);
    server = TestBed.inject(HttpTestingController);
  });

  afterEach(() => server.verify());

  it('keeps monetary amounts as strings and delegates authenticated requests to the existing interceptor', async () => {
    const received = firstValueFrom(service.summary());
    const request = server.expectOne(my);
    expect(request.request.method).toBe('GET');
    expect(request.request.context.get(REQUIRES_AUTH)).toBe(true);
    expect(request.request.headers.get('Authorization')).toBe('Bearer fixture-only');
    request.flush({ exists: true, balance: '9999999999999999.99', currency: 'VND' });
    expect((await received).balance).toBe('9999999999999999.99');
  });

  it('uses the user routes with a string cursor, numeric status, and encoded path segments', () => {
    service.transactions({ cursor: '9223372036854775807' }).subscribe();
    const tx = server.expectOne(r => r.url === my + '/transactions');
    expect(tx.request.params.get('cursor')).toBe('9223372036854775807');
    tx.flush({ items: [], nextCursor: null });
    service.topups({ limit: 5, status: WalletTopupStatus.Pending, cursor: '7.' + id }).subscribe();
    const topups = server.expectOne(r => r.url === my + '/topups');
    expect(topups.request.params.get('status')).toBe('0');
    expect(topups.request.params.get('limit')).toBe('5');
    expect(topups.request.params.get('cursor')).toBe('7.' + id);
    topups.flush({ items: [], nextCursor: null });
    service.topup('a/b').subscribe();
    server.expectOne(my + '/topups/a%2Fb').flush({});
  });

  it('uses the admin list, detail and review contracts', () => {
    service.adminTopups({ status: WalletTopupStatus.Rejected }).subscribe();
    const page = server.expectOne(r => r.url === admin + '/topups');
    expect(page.request.params.get('status')).toBe('2');
    page.flush({ items: [], nextCursor: null });
    service.adminTopup(id).subscribe();
    server.expectOne(admin + '/topups/' + id).flush({});
    service.review(id, { decision: 'reject', rejectionReason: 'Không hợp lệ' }, key).subscribe();
    const review = server.expectOne(admin + '/topups/' + id + '/review');
    expect(review.request.method).toBe('POST');
    expect(review.request.body).toEqual({ decision: 'reject', rejectionReason: 'Không hợp lệ' });
    expect(review.request.headers.get('Idempotency-Key')).toBe(key);
    review.flush({});
  });

  it('sends a single create request and maps unknown outcome without retrying it', async () => {
    const result = firstValueFrom(service.create({ amount: '125000', currency: 'VND' }, key)).catch(walletProblem);
    const create = server.expectOne(my + '/topups');
    expect(create.request.method).toBe('POST');
    expect(create.request.body).toEqual({ amount: '125000', currency: 'VND' });
    expect(create.request.headers.get('Idempotency-Key')).toBe(key);
    create.flush({ code: 'operation_outcome_unknown', detail: 'internal text' }, { status: 503, statusText: 'Unavailable' });
    expect(await result).toMatchObject({ code: 'operation_outcome_unknown', uncertain: true });
    server.expectNone(my + '/topups');
  });

  it('cancels a timed-out POST and never sends a replacement key', async () => {
    vi.useFakeTimers();
    try {
      const operation = firstValueFrom(service.create({ amount: '125000', currency: 'VND' }, key)).catch(walletProblem);
      const pending = server.expectOne(my + '/topups');
      vi.advanceTimersByTime(12_000);
      expect(pending.cancelled).toBe(true);
      expect(await operation).toMatchObject({ code: 'timeout', uncertain: true });
      server.expectNone(my + '/topups');
    } finally {
      vi.useRealTimers();
    }
  });

  it.each([['create-topup', my], ['review-topup', admin]] as const)(
    'looks up %s with its original key in a header', (operation, prefix) => {
      service.receipt(operation, key).subscribe();
      const lookup = server.expectOne(prefix + '/operations/' + operation);
      expect(lookup.request.method).toBe('GET');
      expect(lookup.request.headers.get('Idempotency-Key')).toBe(key);
      expect(lookup.request.urlWithParams).not.toContain(key);
      lookup.flush({});
    },
  );

  it.each([
    [404, 'wallet_unavailable', 'Ví hiện chưa được mở'],
    [503, 'wallet_not_ready', 'chưa sẵn sàng'],
    [404, 'wallet_topup_not_found', 'Không tìm thấy'],
    [401, null, 'đăng nhập lại'],
    [403, null, 'không có quyền'],
    [429, null, 'quá nhanh'],
    [409, 'idempotency_key_reused', 'nội dung khác'],
    [409, 'insufficient_funds', 'không đủ'],
  ] as const)('maps HTTP %s and code %s to localized copy', async (status, code, text) => {
    const result = firstValueFrom(service.summary()).catch(walletProblem);
    server.expectOne(my).flush({ code }, { status, statusText: 'Problem' });
    expect(await result).toMatchObject({ status, code, message: expect.stringContaining(text), uncertain: false });
  });
});

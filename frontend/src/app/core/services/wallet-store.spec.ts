import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AuthService } from '../auth/auth.service';
import { WalletSummary, WalletTopup, WalletTopupStatus } from '../models/wallet.models';
import { WalletApiService } from './wallet-api.service';
import { WalletStore } from './wallet-store';

const url = '/api/v1/wallet/my';
const empty: WalletSummary = { exists: false, balance: '0.00', currency: 'VND', id: null, status: null, updatedAtUtc: null };
const topup: WalletTopup = {
  id: 'a', amount: '10000.00', currency: 'VND', status: WalletTopupStatus.Pending,
  requestedAtUtc: '2026-12-13T00:00:00Z', reviewedAtUtc: null, rejectionReason: null,
};

describe('WalletStore', () => {
  let server: HttpTestingController;
  let store: WalletStore;
  const session = signal<symbol | null>(null);
  const user = signal({ id: 'a', roles: [] as string[] });

  beforeEach(() => {
    session.set(Symbol());
    user.set({ id: 'a', roles: [] });
    TestBed.configureTestingModule({ providers: [
      provideHttpClient(), provideHttpClientTesting(),
      { provide: AuthService, useValue: {
        verifiedSessionScope: session, currentUser: user, hasVerifiedSession: () => !!session(),
      } },
    ] });
    store = TestBed.inject(WalletStore);
    server = TestBed.inject(HttpTestingController);
  });

  afterEach(() => server.verify());

  it('loads an empty wallet and exposes a refresh and an error state', () => {
    const summary = TestBed.runInInjectionContext(() => store.summary());
    expect(summary.state().loading).toBe(true);
    TestBed.tick();
    server.expectOne(url).flush(empty);
    expect(summary.state()).toEqual({ loading: false, value: empty, problem: null });
    summary.reload();
    server.expectOne(url).flush({ code: 'wallet_unavailable' }, { status: 404, statusText: 'Not Found' });
    expect(summary.state().value).toBeNull();
    expect(summary.state().problem?.code).toBe('wallet_unavailable');
  });

  it.each(['same', 'different'])('isolates deferred responses on a %s account login', account => {
    const requests: Subject<WalletSummary>[] = [];
    vi.spyOn(TestBed.inject(WalletApiService), 'summary').mockImplementation(() => {
      const source = new Subject<WalletSummary>();
      requests.push(source);
      return source;
    });
    const summary = TestBed.runInInjectionContext(() => store.summary());
    TestBed.tick();
    requests[0].next({ ...empty, balance: '75000.50' });
    expect(summary.state().value?.balance).toBe('75000.50');
    session.set(null);
    expect(summary.state().value).toBeNull();
    session.set(Symbol());
    if (account === 'different') user.set({ id: 'b', roles: [] });
    requests[0].next({ ...empty, balance: '99999.99' });
    expect(summary.state().value).toBeNull();
    TestBed.tick();
    expect(requests[0].observed).toBe(false);
    requests[1].next(empty);
    expect(summary.state().value?.balance).toBe('0.00');
    requests[0].next({ ...empty, balance: '77777.77' });
    expect(summary.state().value?.balance).toBe('0.00');
  });

  it('deduplicates cursor pages and cancels stale pages when the status filter changes', () => {
    const filter = signal<WalletTopupStatus | null>(null);
    const list = TestBed.runInInjectionContext(() => store.topups(filter));
    TestBed.tick();
    server.expectOne(r => r.url === url + '/topups').flush({ items: [topup], nextCursor: 'next' });
    list.loadMore();
    server.expectOne(r => r.params.get('cursor') === 'next').flush({ items: [topup, { ...topup, id: 'b' }], nextCursor: 'last' });
    expect(list.state().value?.items.map(item => item.id)).toEqual(['a', 'b']);
    list.loadMore();
    const stale = server.expectOne(r => r.params.get('cursor') === 'last');
    filter.set(WalletTopupStatus.Rejected);
    expect(list.state().value).toBeNull();
    TestBed.tick();
    expect(stale.cancelled).toBe(true);
    server.expectOne(r => r.params.get('status') === '2').flush({ items: [], nextCursor: null });
    expect(list.state().value?.items).toEqual([]);
  });

  it('cancels old summary reads and refreshes after a confirmed write without optimistic credit', () => {
    const summary = TestBed.runInInjectionContext(() => store.summary());
    TestBed.tick();
    const stale = server.expectOne(url);
    store.create({ amount: '10000', currency: 'VND' });
    store.create({ amount: '10000', currency: 'VND' });
    const write = server.expectOne(url + '/topups');
    expect(summary.state().value).toBeNull();
    write.flush(topup);
    expect(store.action()?.phase).toBe('confirmed');
    expect(store.action()?.message).toContain('đang chờ');
    TestBed.tick();
    expect(stale.cancelled).toBe(true);
    server.expectOne(url).flush(empty);
    expect(summary.state().value?.balance).toBe('0.00');
  });

  it('keeps the original key and payload through an unknown commit and a receipt miss', () => {
    store.create({ amount: '125000', currency: 'VND' });
    const initial = server.expectOne(url + '/topups');
    const key = initial.request.headers.get('Idempotency-Key');
    expect(key).toMatch(/^.{14}4.{21}$/);
    initial.error(new ProgressEvent('error'));
    expect(store.action()?.phase).toBe('uncertain');
    store.create({ amount: '99999', currency: 'VND' });
    server.expectNone(url + '/topups');
    store.recover();
    const lookup = server.expectOne(url + '/operations/create-topup');
    expect(lookup.request.headers.get('Idempotency-Key')).toBe(key);
    lookup.flush({ code: 'wallet_operation_not_found' }, { status: 404, statusText: 'Not Found' });
    expect(store.locked()).toBe(true);
    store.retry();
    const retry = server.expectOne(url + '/topups');
    expect(retry.request.headers.get('Idempotency-Key')).toBe(key);
    expect(retry.request.body.amount).toBe('125000');
    retry.flush({ code: 'operation_outcome_unknown' }, { status: 503, statusText: 'Unavailable' });
    store.recover();
    server.expectOne(url + '/operations/create-topup').flush({ id: 'receipt', topup });
    expect(store.action()?.receipt?.id).toBe('receipt');
    expect(store.locked()).toBe(false);
  });

  it('erases an unresolved action on logout and does not send its key in a replacement session', () => {
    store.create({ amount: '10000', currency: 'VND' });
    const request = server.expectOne(url + '/topups');
    request.error(new ProgressEvent('error'));
    session.set(null);
    expect(store.action()).toBeNull();
    session.set(Symbol());
    store.recover();
    store.retry();
    server.expectNone(url + '/operations/create-topup');
    server.expectNone(url + '/topups');
  });

  it('blocks admin reads and writes when the current session lacks the role', () => {
    const queue = TestBed.runInInjectionContext(() => store.adminTopups(signal(null)));
    TestBed.tick();
    store.review('id', { decision: 'approve', rejectionReason: null });
    server.expectNone(r => r.url.includes('/admin/wallet'));
    expect(queue.state().value).toBeNull();
  });
});

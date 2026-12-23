import { computed, DestroyRef, effect, inject, Injectable, Signal, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { catchError, EMPTY, filter, map, Observable, of, startWith, Subject, switchMap, takeUntil, tap } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import {
  CreateWalletTopup, ReviewWalletTopup, WalletPage, WalletReceipt, WalletTopup, WalletTopupStatus,
} from '../models/wallet.models';
import { WalletApiService, WalletProblem, walletProblem } from './wallet-api.service';
import { WalletBalanceStore } from './wallet-balance-store';

type Intent =
  | { kind: 'create-topup' | 'demo-topup'; key: string; body: CreateWalletTopup }
  | { kind: 'review-topup'; key: string; id: string; body: ReviewWalletTopup };

interface OperationState {
  phase: 'sending' | 'checking' | 'uncertain' | 'confirmed' | 'error';
  message: string;
  topup?: WalletTopup;
  receipt?: WalletReceipt;
}

interface Operation extends OperationState {
  session: symbol;
  intent: Intent;
}

export interface WalletRead<T> {
  loading: boolean;
  value: T | null;
  problem: WalletProblem | null;
}

const loading = { loading: true, value: null, problem: null };
const idle = { ...loading, loading: false };

@Injectable({ providedIn: 'root' })
export class WalletStore {
  private readonly api = inject(WalletApiService);
  private readonly auth = inject(AuthService);
  private readonly balanceStore = inject(WalletBalanceStore);
  private readonly destroyRef = inject(DestroyRef);
  private readonly revision = signal(0);
  private readonly current = signal<Operation | null>(null);
  private readonly session = this.auth.verifiedSessionScope;
  private readonly sessionChanges = toObservable(this.session);
  private activeSummaryWatchers = 0;
  readonly admin = computed(() => this.auth.currentUser()?.roles.includes('Admin') === true);

  readonly action = computed(() => {
    const entry = this.active();
    if (!entry) return null;
    const { phase, message, topup, receipt, intent } = entry;
    return { phase, message, topup, receipt, kind: intent.kind, target: intent.kind === 'review-topup' ? intent.id : null };
  });
  readonly locked = computed(() => {
    const phase = this.action()?.phase;
    return phase === 'sending' || phase === 'checking' || phase === 'uncertain';
  });

  constructor() {
    effect(() => {
      const session = this.session();
      const admin = this.admin();
      untracked(() => {
        const entry = this.current();
        if (entry && (entry.session !== session || (entry.intent.kind === 'review-topup' && !admin))) {
          this.current.set(null);
        }
      });
    });
  }

  summary() {
    this.activeSummaryWatchers++;
    inject(DestroyRef).onDestroy(() => {
      this.activeSummaryWatchers = Math.max(0, this.activeSummaryWatchers - 1);
    });
    return this.watch(() => true, () => this.api.summary().pipe(
      tap(value => this.balanceStore.setSummary(value)),
    ));
  }

  transactions(enabled = () => true) {
    return this.watch(
      () => enabled() ? true : null,
      (_query, cursor) => this.api.transactions({ cursor }),
      result => result.nextCursor, (prior, page) => mergePage(prior, page, item => item.id),
    );
  }

  topups(status: Signal<WalletTopupStatus | null>, enabled = () => true) {
    return this.watch(
      () => enabled() ? { status: status() } : null,
      (query, cursor) => this.api.topups({ ...query, cursor }),
      result => result.nextCursor, (prior, page) => mergePage(prior, page, item => item.id),
    );
  }

  adminTopups(status: Signal<WalletTopupStatus | null>) {
    return this.watch(
      () => this.admin() ? { status: status() } : null,
      (query, cursor) => this.api.adminTopups({ ...query, cursor }),
      result => result.nextCursor, (prior, page) => mergePage(prior, page, item => item.topup.id),
    );
  }

  topup(id: Signal<string | null>) {
    return this.watch(id, value => this.api.topup(value));
  }

  adminTopup(id: Signal<string | null>) {
    return this.watch(() => this.admin() ? id() : null, value => this.api.adminTopup(value));
  }

  create(body: CreateWalletTopup): void {
    if (this.locked()) return;
    this.begin({ kind: 'create-topup', key: crypto.randomUUID(), body: { ...body } });
  }

  createDemo(body: CreateWalletTopup): void {
    if (this.locked()) return;
    this.begin({ kind: 'demo-topup', key: crypto.randomUUID(), body: { ...body } });
  }

  review(id: string, body: ReviewWalletTopup): void {
    if (this.locked() || !this.admin()) return;
    this.begin({ kind: 'review-topup', key: crypto.randomUUID(), id, body: { ...body } });
  }

  recover(): void {
    const entry = this.active();
    if (entry?.phase !== 'uncertain' || !this.canUse(entry)) return;
    const pending: Operation = { ...entry, phase: 'checking', message: 'Đang tra cứu biên nhận…' };
    this.current.set(pending);
    const operation = entry.intent.kind === 'review-topup' ? 'review-topup' : 'create-topup';
    this.api.receipt(operation, entry.intent.key).pipe(
      takeUntil(this.sessionChanges.pipe(filter(session => session !== entry.session))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe({
      next: receipt => this.confirm(pending, receipt.topup, receipt),
      error: error => {
        if (this.active() !== pending) return;
        this.current.set({ ...entry, message: walletProblem(error).message });
      },
    });
  }

  retry(): void {
    const entry = this.active();
    if (entry?.phase === 'uncertain' && this.canUse(entry)) this.send(entry, true);
  }

  dismiss(): void {
    if (!this.locked()) this.current.set(null);
  }

  refresh(): void {
    this.revision.update(value => value + 1);
    if (this.activeSummaryWatchers === 0 && (this.balanceStore.summary() !== null || this.balanceStore.unavailable())) {
      this.balanceStore.refresh();
    }
  }

  private begin(intent: Intent): void {
    const session = this.session();
    if (!session || !this.auth.hasVerifiedSession()) return;
    this.send({ session, intent, phase: 'sending', message: '' }, false);
  }

  private canUse(entry: Operation): boolean {
    return this.auth.hasVerifiedSession() && this.session() === entry.session &&
      (entry.intent.kind !== 'review-topup' || this.admin());
  }

  private active(): Operation | null {
    const entry = this.current();
    return entry?.session === this.session() && (entry.intent.kind !== 'review-topup' || this.admin()) ? entry : null;
  }

  private send(entry: Operation, retry: boolean): void {
    if (!this.canUse(entry)) return;
    const pending: Operation = { ...entry, phase: 'sending', message: 'Đang gửi yêu cầu…' };
    this.current.set(pending);
    const intent = entry.intent;
    let request: Observable<WalletTopup | WalletReceipt>;
    switch (intent.kind) {
      case 'create-topup': request = this.api.create(intent.body, intent.key); break;
      case 'demo-topup': request = this.api.createDemoTopup(intent.body, intent.key); break;
      case 'review-topup': request = this.api.review(intent.id, intent.body, intent.key); break;
    }
    request.pipe(
      takeUntil(this.sessionChanges.pipe(filter(session => session !== entry.session))),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe({
      next: value => 'topup' in value ? this.confirm(pending, value.topup, value) : this.confirm(pending, value),
      error: error => {
        if (this.active() !== pending) return;
        const problem = walletProblem(error);
        // Once a write is uncertain, a failed retry does not resolve the original write.
        const uncertain = retry || problem.uncertain;
        this.current.set({ ...pending, phase: uncertain ? 'uncertain' : 'error', message: problem.message });
        if (problem.status === 403 || problem.status === 409 || problem.code === 'wallet_frozen') {
          this.revision.update(value => value + 1);
        }
      },
    });
  }

  private confirm(entry: Operation, topup: WalletTopup, receipt?: WalletReceipt): void {
    if (this.active() !== entry) return;
    if (entry.intent.kind === 'demo-topup' && (receipt?.outcomeCode !== 'demo_topup_credited' ||
      topup.status !== WalletTopupStatus.Approved)) {
      this.current.set({ ...entry, phase: 'uncertain', message: 'Chưa xác minh được giao dịch nạp tiền ảo.' });
      return;
    }
    const message = entry.intent.kind === 'demo-topup' ? 'Nạp tiền ảo thành công.' : entry.intent.kind === 'create-topup'
      ? 'Yêu cầu nạp tiền đã được gửi và đang chờ Admin duyệt.'
      : topup.status === WalletTopupStatus.Approved ? 'Yêu cầu nạp tiền đã được phê duyệt.'
        : 'Yêu cầu nạp tiền đã được từ chối.';
    this.current.set({ ...entry, phase: 'confirmed', message, topup, receipt });
    this.revision.update(value => value + 1);
    if (this.activeSummaryWatchers === 0 && this.balanceStore.summary() !== null) {
      this.balanceStore.refresh();
    }
  }

  private watch<Q, T>(
    parameters: () => Q | null,
    read: (query: Q, cursor: string | null) => Observable<T>,
    nextCursor?: (data: T) => string | null,
    append?: (previous: T, next: T) => T,
  ) {
    const changes = new Subject<'reload' | 'more'>();
    const target = computed(() => {
      const session = this.session();
      const query = parameters();
      const revision = this.revision();
      return session && query !== null ? { session, query, revision } : null;
    });
    const latest = toSignal(toObservable(target).pipe(
      switchMap(ticket => {
        if (!ticket) return of(null);
        let value: T | null = null;
        let busy = false;
        return changes.pipe(
          startWith('reload' as const),
          filter(action => target() === ticket && (action === 'reload' || !busy)),
          switchMap(action => {
            if (action === 'reload') value = null;
            const cursor = action === 'more' && value !== null ? nextCursor?.(value) ?? null : null;
            if (action === 'more' && !cursor) return EMPTY;
            busy = true;
            return read(ticket.query, cursor).pipe(
              map(result => {
                busy = false;
                value = value !== null && cursor && append ? append(value, result) : result;
                return { ticket, view: { value, loading: false, problem: null } as WalletRead<T> };
              }),
              catchError(error => {
                busy = false;
                const problem = walletProblem(error);
                if (problem.status === 401 || problem.status === 403 ||
                    problem.code === 'wallet_unavailable' || problem.code === 'wallet_not_ready') value = null;
                return of({ ticket, view: { value, loading: false, problem } });
              }),
              startWith({ ticket, view: { value, loading: true, problem: null } }),
            );
          }),
        );
      }),
    ));
    return {
      state: computed<WalletRead<T>>(() => {
        const ticket = target();
        const result = latest();
        return ticket ? result?.ticket === ticket ? result.view : loading : idle;
      }),
      reload: () => changes.next('reload'),
      loadMore: () => changes.next('more'),
    };
  }
}

function mergePage<T>(previous: WalletPage<T>, next: WalletPage<T>, id: (item: T) => string): WalletPage<T> {
  return { ...next, items: [...new Map([...previous.items, ...next.items].map(item => [id(item), item])).values()] };
}

import { DOCUMENT } from '@angular/common';
import { computed, DestroyRef, inject, Injectable, InjectionToken, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router } from '@angular/router';
import { catchError, EMPTY, filter, interval, map, merge, Observable, of, startWith, Subject, switchMap, takeUntil } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { AdminPendingStore } from './admin-pending.store';
import { InAppNotification, NotificationApiService } from './notification-api.service';
import { SupportChatService } from './support-chat.service';

export const ADMIN_NOTIFICATION_POLL_MS = new InjectionToken<number>('ADMIN_NOTIFICATION_POLL_MS', {
  providedIn: 'root',
  factory: () => 30_000,
});

interface State {
  readonly session: symbol | null;
  readonly items: readonly InAppNotification[];
  readonly cursor: string | null;
  readonly unread: number | null;
  readonly loading: boolean;
  readonly updating: boolean;
  readonly listError: boolean;
  readonly failedCursor: string | null;
  readonly updateError: boolean;
}

const empty: State = { session: null, items: [], cursor: null, unread: null,
  loading: false, updating: false, listError: false, failedCursor: null, updateError: false };

@Injectable({ providedIn: 'root' })
export class NotificationStore {
  private readonly api = inject(NotificationApiService);
  private readonly auth = inject(AuthService);
  private readonly support = inject(SupportChatService);
  private readonly adminPending = inject(AdminPendingStore);
  private readonly document = inject(DOCUMENT);
  private readonly pollMs = inject(ADMIN_NOTIFICATION_POLL_MS);
  private readonly destroy = inject(DestroyRef);
  private readonly session = this.auth.verifiedSessionScope;
  private readonly sessions = toObservable(this.session);
  private readonly data = signal<State>(empty);
  private readonly counts = new Subject<void>();
  private readonly pages = new Subject<{ session: symbol; cursor: string | null }>();

  readonly view = computed(() => this.data().session === this.session() ? this.data() : empty);
  readonly canMarkAll = computed(() => {
    const { items, unread, loading, updating, listError } = this.view();
    return !loading && !updating && !listError && (unread === null ? items.some(item => !item.isRead) : unread > 0);
  });

  constructor() {
    this.sessions.pipe(
      switchMap(session => {
        if (this.data().session !== session) this.data.set({ ...empty, session });
        if (!session) return EMPTY;
        const isAdmin = this.auth.currentUser()?.roles.includes('Admin') === true;
        const poll$ = isAdmin && this.pollMs > 0
          ? interval(this.pollMs).pipe(filter(() => this.document.visibilityState !== 'hidden'))
          : EMPTY;
        return merge(this.counts, poll$).pipe(startWith(undefined), switchMap(() => this.api.unreadCount().pipe(
          map(result => ({ session, count: result.count })), catchError(() => of({ session, count: null })),
        )));
      }),
      takeUntilDestroyed(this.destroy),
    ).subscribe(({ session, count }) => this.update(session, { unread: count }));

    this.pages.pipe(
      switchMap(request => this.api.list(request.cursor).pipe(
        map(page => ({ request, page })), catchError(() => of({ request, page: null })),
        takeUntil(this.sessionEnded(request.session)),
      )),
      takeUntilDestroyed(this.destroy),
    ).subscribe(({ request, page }) => {
      if (!page) {
        this.update(request.session, { loading: false, listError: true, failedCursor: request.cursor });
        return;
      }
      const previous = request.cursor ? this.view().items : [];
      const items = [...new Map([...previous, ...page.items].map(item => [item.id, item])).values()];
      this.update(request.session, { items, cursor: page.nextCursor, loading: false, listError: false });
    });

    this.support.adminNotification$.pipe(
      filter(() => !!this.session() && this.auth.currentUser()?.roles.includes('Admin') === true),
      takeUntilDestroyed(this.destroy),
    ).subscribe(() => {
      this.counts.next();
      this.adminPending.refresh();
      if (this.view().items.length > 0) this.fetchPage(null);
    });

    inject(Router).events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      filter(event => /^\/checkout\/[^/]+\/result(?:[?#]|$)/.test(event.urlAfterRedirects)),
      takeUntilDestroyed(this.destroy),
    ).subscribe(() => this.counts.next());
  }

  load(): void { this.fetchPage(null); }

  refreshUnread(): void {
    if (this.session()) this.counts.next();
  }

  retry(): void { this.fetchPage(this.view().failedCursor); }

  loadMore(): void {
    const cursor = this.view().cursor;
    if (cursor) this.fetchPage(cursor);
  }

  markRead(item: InAppNotification): void {
    if (!item.isRead) this.mark(item.id);
  }

  markAllRead(): void {
    if (this.canMarkAll()) this.mark();
  }

  private fetchPage(cursor: string | null): void {
    const session = this.session();
    if (!session || this.view().loading || this.view().updating) return;
    if (this.data().session !== session) this.data.set({ ...empty, session });
    this.update(session, { loading: true, listError: false });
    this.pages.next({ session, cursor });
  }

  private mark(id?: string): void {
    const session = this.session();
    const state = this.view();
    if (!session || state.session !== session || state.loading || state.updating) return;
    this.update(session, { updating: true, updateError: false });
    const write: Observable<InAppNotification | void> = id ? this.api.markRead(id) : this.api.markAllRead();
    write.pipe(takeUntil(this.sessionEnded(session)), takeUntilDestroyed(this.destroy)).subscribe({
      next: item => {
        if (session !== this.session()) return;
        this.update(session, { updating: false });
        if (item) this.update(session, { items: this.view().items.map(old => old.id === item.id ? item : old) });
        else this.load();
        this.counts.next();
      },
      error: () => this.update(session, { updating: false, updateError: true }),
    });
  }

  private update(session: symbol, changes: Partial<State>): void {
    if (this.session() === session && this.data().session === session) {
      this.data.update(state => ({ ...state, ...changes }));
    }
  }

  private sessionEnded(session: symbol) {
    return this.sessions.pipe(filter(current => current !== session));
  }
}

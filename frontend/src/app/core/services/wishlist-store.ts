import { DOCUMENT } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, effect, inject, Injectable, Signal, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import {
  catchError, defer, EMPTY, exhaustMap, filter, finalize, fromEvent, map, merge, Observable, of,
  ReplaySubject, share, shareReplay, startWith, takeUntil, tap, throwError,
} from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { WishlistItem } from '../models/wishlist.models';
import { wishlistGameIds, WishlistService } from './wishlist.service';

type Membership = 'unknown' | 'loading' | 'saved' | 'not-saved' | 'error';
interface Entry {
  membership: Membership;
  pending: boolean;
  message: string | null;
}
interface ReadInterest {
  ids: ReadonlySet<string>;
  isCurrent: () => boolean;
}
interface Flight {
  session: symbol;
  interests: Set<ReadInterest>;
  result: Observable<void>;
}
const unknown: Entry = { membership: 'unknown', pending: false, message: null };
const membershipEntry = (saved: boolean): Entry => ({ ...unknown, membership: saved ? 'saved' : 'not-saved' });

function hasWishlistProblemCode(error: unknown, code: string): boolean {
  if (!(error instanceof HttpErrorResponse) || error.status !== 404) return false;
  const body: unknown = error.error;
  return body !== null && typeof body === 'object' && 'code' in body && body.code === code;
}

@Injectable({ providedIn: 'root' })
export class WishlistStore {
  private readonly api = inject(WishlistService);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly document = inject(DOCUMENT);
  private readonly entries = signal<{ session: symbol; games: ReadonlyMap<string, Entry> } | null>(null);
  private readonly flights = new Map<string, Flight>();
  private readonly changed = signal(0);
  readonly mutationVersion = this.changed.asReadonly();
  readonly foreground = fromEvent(this.document, 'visibilitychange').pipe(
    filter(() => this.document.visibilityState === 'visible'),
    share(),
  );

  // A verified session publishes a fresh user value after /auth/me, including a re-login as the same account.
  // Reading the user signal also invalidates this scope when a logout/login is batched into one render.
  readonly session = computed(() => this.auth.isAuthenticated() && this.auth.currentUser() ? Symbol() : null);
  private readonly sessionChanges = toObservable(this.session);

  constructor() {
    effect(() => {
      const session = this.session();
      untracked(() => {
        if (this.entries()?.session !== session) this.entries.set(null);
      });
    });
  }

  entry(gameId: string): Entry {
    const state = this.entries();
    return state && state.session === this.session() ? state.games.get(gameId.toLowerCase()) ?? unknown : unknown;
  }

  watchVisibleGames(ids: Signal<readonly string[]>): void {
    effect(onCleanup => {
      const session = this.session();
      const visible = ids();
      if (!session || !visible.length) return;
      const sub = untracked(() => this.foreground.pipe(
        startWith(undefined),
        exhaustMap(() => this.read(visible, idsToRead => this.api.getBatchStatus(idsToRead).pipe(
          map(result => new Set(wishlistGameIds(result.savedGameIds))),
        ), () => ids() === visible)),
      ).subscribe());
      onCleanup(() => sub.unsubscribe());
    });
  }

  watchGame(id: Signal<string | null>): void {
    effect(onCleanup => {
      const session = this.session();
      const gameId = id();
      if (!session || !gameId) return;
      const sub = untracked(() => this.foreground.pipe(
        startWith(undefined),
        exhaustMap(() => this.loadMembership(gameId, () => id() === gameId)),
      ).subscribe());
      onCleanup(() => sub.unsubscribe());
    });
  }

  loadMembership(gameId: string, isCurrent?: () => boolean): Observable<void> {
    return this.read([gameId], ([id]) => this.api.getMembership(id).pipe(
      map(() => new Set([id])),
      catchError((error: unknown) => hasWishlistProblemCode(error, 'wishlist_item_not_found')
        ? of(new Set<string>()) : throwError(() => error)),
    ), isCurrent);
  }

  rememberPage(session: symbol, items: readonly WishlistItem[]): void {
    this.update(session, games => {
      for (const id of wishlistGameIds(items.map(item => item.gameId))) {
        if (!games.get(id)?.pending) games.set(id, membershipEntry(true));
      }
    });
  }

  toggle(gameId: string): Observable<boolean> {
    const session = this.verifiedScope();
    const [id] = wishlistGameIds([gameId]);
    if (!session || !id) return EMPTY;
    const current = this.entry(id);
    if (current.pending || (current.membership !== 'saved' && current.membership !== 'not-saved')) return EMPTY;
    const save = current.membership === 'not-saved';
    const pending: Entry = { ...current, pending: true, message: null };
    // The older batch can still finish for its other IDs. A later read for this ID must not join it.
    this.flights.delete(id);
    this.update(session, games => games.set(id, pending));
    const request: Observable<unknown> = save ? this.api.addWishlist(id) : this.api.removeWishlist(id);
    const completed = new ReplaySubject<boolean>(1);
    request.pipe(
      takeUntil(this.sessionChanges.pipe(filter(() => this.session() !== session))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => completed.complete()),
    ).subscribe({
      next: () => {
        if (this.verifiedScope() !== session || this.entry(id) !== pending) return;
        this.update(session, games => games.set(id, membershipEntry(save)));
        this.changed.update(version => version + 1);
        completed.next(save);
      },
      error: (error: unknown) => {
        if (this.verifiedScope() !== session || this.entry(id) !== pending) return;
        const unavailable = save && hasWishlistProblemCode(error, 'wishlist_game_unavailable');
        this.update(session, games => games.set(id, {
          ...current, message: unavailable ? 'This game is no longer available to save.' : 'Could not update your wishlist. Try again.',
        }));
      },
    });
    return completed.asObservable();
  }

  private read(
    ids: readonly string[], request: (ids: string[]) => Observable<Set<string>>, isCurrent = () => true,
  ): Observable<void> {
    return defer(() => {
      const session = this.verifiedScope();
      if (!session) return EMPTY;
      const candidates = wishlistGameIds(ids).filter(id => !this.entry(id).pending);
      const missing: string[] = [];
      const shared = new Set<Flight>();
      for (const id of candidates) {
        const flight = this.flights.get(id);
        if (flight?.session === session) shared.add(flight);
        else missing.push(id);
      }
      if (missing.length) shared.add(this.startRead(session, missing, request));
      if (!shared.size) return EMPTY;
      const interest = { ids: new Set(candidates), isCurrent };
      for (const flight of shared) flight.interests.add(interest);
      return merge(...[...shared].map(flight => flight.result)).pipe(
        finalize(() => shared.forEach(flight => flight.interests.delete(interest))),
      );
    });
  }

  private startRead(session: symbol, ids: string[], request: (ids: string[]) => Observable<Set<string>>): Flight {
    const previous = new Map(ids.map(id => [id, this.entry(id)]));
    const tickets = new Map<string, Entry>();
    this.update(session, games => {
      for (const [id, entry] of previous) {
        // Preserve a verified value while refreshing so a user can still mutate it.
        const ticket: Entry = entry.membership === 'saved' || entry.membership === 'not-saved'
          ? { ...entry, message: null } : { ...unknown, membership: 'loading' };
        tickets.set(id, ticket);
        games.set(id, ticket);
      }
    });
    const interests = new Set<ReadInterest>();
    const settle = (value: (id: string) => Entry, requireInterest: boolean) => this.update(session, games => {
      for (const [id, ticket] of tickets) {
        if (games.get(id) === ticket && (!requireInterest ||
            [...interests].some(interest => interest.ids.has(id) && interest.isCurrent()))) {
          games.set(id, value(id));
        }
      }
    });
    const result = defer(() => request(ids)).pipe(
      takeUntil(this.sessionChanges.pipe(filter(() => this.session() !== session))),
      takeUntilDestroyed(this.destroyRef),
      tap(saved => {
        if (this.verifiedScope() === session) settle(id => membershipEntry(saved.has(id)), true);
      }),
      map(() => undefined),
      catchError(() => {
        if (this.verifiedScope() === session) {
          settle(() => ({ ...unknown, membership: 'error', message: 'Could not check your wishlist.' }), true);
        }
        return of(undefined);
      }),
      finalize(() => {
        for (const id of ids) {
          if (this.flights.get(id) === flight) this.flights.delete(id);
        }
        settle(id => previous.get(id) ?? unknown, false);
      }),
      shareReplay({ bufferSize: 1, refCount: true }),
    );
    const flight: Flight = { session, interests, result };
    ids.forEach(id => this.flights.set(id, flight));
    return flight;
  }

  private verifiedScope(): symbol | null {
    return this.auth.hasVerifiedSession() ? this.session() : null;
  }

  private update(session: symbol, apply: (games: Map<string, Entry>) => void): void {
    if (this.session() !== session) return;
    const state = this.entries();
    const games = new Map(state?.session === session ? state.games : undefined);
    apply(games);
    this.entries.set({ session, games });
  }
}

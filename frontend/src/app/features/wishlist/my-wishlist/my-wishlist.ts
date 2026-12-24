import { DatePipe, DOCUMENT } from '@angular/common';
import { afterRenderEffect, ChangeDetectionStrategy, Component, computed, ElementRef, inject, signal, viewChild } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, exhaustMap, filter, map, of, scan, startWith, switchMap } from 'rxjs';
import { Page } from '../../../core/models/game-store.models';
import { WishlistItem } from '../../../core/models/wishlist.models';
import { WishlistStore } from '../../../core/services/wishlist-store';
import { WishlistService } from '../../../core/services/wishlist.service';
import { GameArtwork } from '../../store/components/game-artwork/game-artwork';
import { cardArtwork, gamePrice, storeError } from '../../store/store-presentation';
import { WishlistButton } from '../wishlist-button/wishlist-button';

type Result = { kind: 'ready'; page: Page<WishlistItem>; warning?: string } | { kind: 'error'; message: string };
type FocusRequest = { session: symbol; origin: Element | null; item?: { index: number; page: number } };

@Component({
  imports: [DatePipe, RouterLink, GameArtwork, WishlistButton],
  templateUrl: './my-wishlist.html',
  styleUrl: './my-wishlist.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MyWishlist {
  private readonly api = inject(WishlistService);
  private readonly wishlist = inject(WishlistStore);
  private readonly document = inject(DOCUMENT);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly heading = viewChild.required<ElementRef<HTMLHeadingElement>>('heading');
  private readonly retryButton = viewChild<ElementRef<HTMLButtonElement>>('retryButton');
  private readonly focusRequest = signal<FocusRequest | null>(null);
  // Record the server-resolved page without starting a second reactive load.
  private position: { session: symbol; page: number } | null = null;
  private readonly refreshed = signal(0);
  private readonly request = computed(() => {
    const session = this.wishlist.session();
    if (!session) return null;
    this.refreshed();
    this.wishlist.mutationVersion();
    return { session };
  });
  private readonly response = toSignal(toObservable(this.request).pipe(
    switchMap(request => {
      if (!request) return of(null);
      return this.wishlist.foreground.pipe(
        map(() => true),
        startWith(false),
        exhaustMap(background => {
          const page = this.position?.session === request.session ? this.position.page : 1;
          return this.readPage(request.session, page, () => this.request() === request).pipe(
            map(result => ({ result, background })),
          );
        }),
        scan((previous: Result | null, { result, background }): Result =>
          background && previous?.kind === 'ready' && result.kind === 'error'
            ? { ...previous, warning: result.message } : result, null),
        map(result => ({ request, result })),
      );
    }),
  ), { initialValue: null });

  protected readonly result = computed<Result | { kind: 'loading' | 'signed-out' }>(() => {
    const request = this.request();
    if (!request) return { kind: 'signed-out' };
    const response = this.response();
    return response?.request === request && response.result ? response.result : { kind: 'loading' };
  });
  protected readonly pricing = gamePrice;
  protected readonly fallback = cardArtwork;

  constructor() {
    afterRenderEffect(() => {
      const intent = this.focusRequest();
      if (!intent) return;
      if (intent.session !== this.wishlist.session()) {
        this.focusRequest.set(null);
        return;
      }
      const state = this.result();
      if (state.kind === 'loading') return;
      this.focusRequest.set(null);
      const active = this.document.activeElement;
      if (active && active !== this.document.body && active !== intent.origin) return;
      if (state.kind === 'error' && this.retryButton()) {
        this.retryButton()?.nativeElement.focus();
        return;
      }
      if (state.kind === 'ready' && intent.item?.page === state.page.pageNumber) {
        const buttons = this.host.querySelectorAll<HTMLButtonElement>('app-wishlist-button button');
        const target = buttons[Math.min(intent.item.index, buttons.length - 1)];
        if (target && !target.disabled) {
          target.focus();
          return;
        }
      }
      this.heading().nativeElement.focus();
    });
  }

  protected changePage(page: number): void {
    const session = this.wishlist.session();
    if (!session || page < 1 || page > 1_000_000) return;
    this.position = { session, page };
    this.retry();
  }

  protected afterRemove(index: number, page: number): void {
    this.restoreFocus({ index, page });
  }

  protected retry(): void {
    this.restoreFocus();
    this.refreshed.update(value => value + 1);
  }

  private restoreFocus(item?: FocusRequest['item']): void {
    const session = this.wishlist.session();
    const origin = this.document.activeElement;
    if (session && (!origin || origin === this.document.body || this.host.contains(origin))) {
      this.focusRequest.set({ session, origin, item });
    }
  }

  private readPage(session: symbol, requested: number, isCurrent: () => boolean) {
    return this.api.getMyWishlist(requested).pipe(
      filter(isCurrent),
      switchMap(page => {
        const last = Math.max(1, page.totalPages);
        const correction = requested > last ? last :
          requested > 1 && !page.items.length && page.totalCount > 0 ? requested - 1 : requested;
        // At most one corrective HTTP request per load, even if data keeps changing.
        return correction === requested ? of(page) : this.api.getMyWishlist(correction);
      }),
      filter(isCurrent),
      map((page): Result => {
        if (!page.items.length && page.totalCount > 0) {
          return { kind: 'error', message: 'Danh sách yêu thích đã thay đổi trong lúc tải. Vui lòng thử lại.' };
        }
        this.position = { session, page: page.totalCount === 0 ? 1 : page.pageNumber };
        this.wishlist.rememberPage(session, page.items);
        return { kind: 'ready', page };
      }),
      catchError(error => of<Result>({ kind: 'error', message: storeError(error, true) })),
    );
  }
}

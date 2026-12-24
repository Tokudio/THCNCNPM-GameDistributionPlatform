import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, input, Signal, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { catchError, Observable, map, of, switchMap } from 'rxjs';
import { loginUrl } from '../../../core/auth/auth.guards';
import { AuthService } from '../../../core/auth/auth.service';
import { Review, ReviewApiService } from '../../../core/services/review-api.service';

type ReviewScope = { game: string; session: string | null };

function loadReviews<Context, Data>(context: Signal<Context>, request: (current: Context) => Observable<Data>) {
  const result = toSignal(toObservable(context).pipe(switchMap(current => request(current).pipe(
    map(data => ({ current, state: { kind: 'ready', data } as const })),
    catchError(() => of({ current, state: { kind: 'error' } as const })),
  ))));
  return computed(() => {
    const value = result();
    return value?.current === context() ? value?.state : undefined;
  });
}

@Component({
  selector: 'app-game-reviews',
  imports: [DatePipe, DecimalPipe, FormsModule, RouterLink],
  templateUrl: './game-reviews.html',
  styleUrl: './game-reviews.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GameReviews {
  readonly gameId = input.required<string>();
  readonly ownership = input.required<string>();

  private readonly auth = inject(AuthService);
  private readonly api = inject(ReviewApiService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly scope = computed(() => ({ game: this.gameId(), session: this.auth.getAccessToken() }));
  private readonly refreshSummary = signal(0);
  private readonly refreshMine = signal(0);
  private readonly refreshList = signal(0);
  private readonly requestedPage = signal<{ scope: ReviewScope; page: number } | null>(null);
  protected readonly page = computed(() => {
    const request = this.requestedPage();
    return request?.scope === this.scope() ? request.page : 1;
  });
  protected readonly summary = loadReviews(
    computed(() => ({ game: this.gameId(), refresh: this.refreshSummary() })),
    ({ game }) => this.api.summary(game),
  );
  protected readonly mine = loadReviews(
    computed(() => ({ scope: this.scope(), refresh: this.refreshMine() })),
    ({ scope }) => scope.session ? this.api.mine(scope.game) : of(null),
  );
  protected readonly list = loadReviews(
    computed(() => ({ scope: this.scope(), page: this.page(), refresh: this.refreshList() })),
    ({ scope, page }) => this.api.list(scope.game, page),
  );
  protected readonly signedIn = computed(() => !!this.scope().session);
  protected readonly isAdmin = computed(() => this.auth.currentUser?.()?.roles.includes('Admin') === true);
  protected readonly login = computed(() => loginUrl(this.router, '/store/games/' + this.gameId()));
  protected readonly rating = signal(0);
  protected readonly comment = signal('');
  protected readonly editing = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
  protected readonly moderatingReviewId = signal<string | null>(null);
  protected readonly moderationReason = signal('');
  protected readonly stars = [1, 2, 3, 4, 5];
  protected readonly canSubmit = computed(() => this.stars.includes(this.rating()) && this.comment().length <= 1000 && !this.busy());

  constructor() {
    effect(() => {
      this.scope();
      this.reset();
      this.busy.set(false);
    });
  }

  protected go(page: number): void { this.requestedPage.set({ scope: this.scope(), page }); }
  protected retry(part: 'summary' | 'mine' | 'list'): void {
    const refresh = { summary: this.refreshSummary, mine: this.refreshMine, list: this.refreshList };
    refresh[part].update(value => value + 1);
  }

  private reload(): void {
    this.retry('summary');
    this.retry('mine');
    this.retry('list');
  }

  protected edit(review: Review): void {
    this.rating.set(review.rating);
    this.comment.set(review.comment ?? '');
    this.editing.set(true);
    this.message.set('');
  }

  protected reset(): void {
    this.rating.set(0);
    this.comment.set('');
    this.editing.set(false);
    this.moderatingReviewId.set(null);
    this.moderationReason.set('');
    this.message.set('');
  }

  protected openModeration(reviewId: string): void {
    this.moderatingReviewId.set(reviewId);
    this.moderationReason.set('');
    this.message.set('');
  }

  protected cancelModeration(): void {
    this.moderatingReviewId.set(null);
    this.moderationReason.set('');
  }

  protected confirmHide(review: Review): void {
    if (!this.isAdmin() || this.busy()) return;
    this.mutate(() => this.api.hideReview(review.id, this.moderationReason()));
  }

  protected restore(review: Review): void {
    if (!this.isAdmin() || this.busy()) return;
    this.mutate(() => this.api.restoreReview(review.id));
  }

  protected save(review: Review | null): void {
    if (!this.canSubmit() || !this.signedIn() || (!review && this.ownership() !== 'owned')) return;
    this.mutate(() => this.api.save(this.gameId(), review?.id, {
      rating: this.rating(), comment: this.comment().trim() || null,
    }));
  }

  protected remove(review: Review, dialog: HTMLDialogElement): void {
    dialog.close();
    if (!this.busy() && this.signedIn()) this.mutate(() => this.api.delete(this.gameId(), review.id));
  }

  private mutate(operation: () => Observable<unknown>): void {
    const scope = this.scope();
    this.busy.set(true);
    this.message.set('');
    operation().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => {
        if (scope !== this.scope()) return;
        this.busy.set(false);
        this.reset();
        this.go(1);
        this.reload();
      },
      error: (error: unknown) => {
        if (scope !== this.scope()) return;
        this.busy.set(false);
        const status = error instanceof HttpErrorResponse ? error.status : 0;
        if (status === 404 || status === 409) {
          this.reset();
          this.reload();
        }
        const messages: Record<number, string> = {
          401: 'Phiên đăng nhập đã hết hạn. Hãy đăng nhập lại.',
          403: 'Bạn không có quyền thực hiện thao tác này.',
          404: 'Đánh giá hoặc trò chơi không còn khả dụng.',
          409: 'Bạn đã đánh giá trò chơi này. Danh sách đang được cập nhật.',
        };
        this.message.set(messages[status] ?? 'Không lưu được thay đổi. Vui lòng thử lại.');
      },
    });
  }
}

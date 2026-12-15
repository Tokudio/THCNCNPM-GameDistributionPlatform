import { DatePipe, DecimalPipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { catchError, forkJoin, Observable, map, of, switchMap } from 'rxjs';
import { loginUrl } from '../../../core/auth/auth.guards';
import { AuthService } from '../../../core/auth/auth.service';
import { Review, ReviewApiService } from '../../../core/services/review-api.service';

type ReviewScope = { game: string; session: string | null };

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
  private readonly refresh = signal(0);
  private readonly requestedPage = signal<{ scope: ReviewScope; page: number } | null>(null);
  protected readonly page = computed(() => {
    const request = this.requestedPage();
    return request?.scope === this.scope() ? request.page : 1;
  });
  private readonly reviewContext = computed(() => ({ scope: this.scope(), refresh: this.refresh() }));
  private readonly listContext = computed(() => ({ reviews: this.reviewContext(), page: this.page() }));
  private readonly detailsResult = toSignal(toObservable(this.reviewContext).pipe(switchMap(context => forkJoin({
    summary: this.api.summary(context.scope.game),
    mine: context.scope.session ? this.api.mine(context.scope.game) : of(null),
  }).pipe(
    map(data => ({ context, data, error: false })),
    catchError(() => of({ context, data: null, error: true })),
  ))));
  private readonly listResult = toSignal(toObservable(this.listContext).pipe(switchMap(context =>
    this.api.list(context.reviews.scope.game, context.page).pipe(
      map(data => ({ context, data, error: false })),
      catchError(() => of({ context, data: null, error: true })),
    ),
  )));
  protected readonly details = computed(() => {
    const result = this.detailsResult();
    return result?.context === this.reviewContext() ? result : null;
  });
  protected readonly list = computed(() => {
    const result = this.listResult();
    return result?.context === this.listContext() ? result : null;
  });
  protected readonly signedIn = computed(() => !!this.scope().session);
  protected readonly login = computed(() => loginUrl(this.router, '/store/games/' + this.gameId()));
  protected readonly rating = signal(0);
  protected readonly comment = signal('');
  protected readonly editing = signal(false);
  protected readonly busy = signal(false);
  protected readonly message = signal('');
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
  protected retry(): void { this.refresh.update(value => value + 1); }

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
    this.message.set('');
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
        this.retry();
      },
      error: (error: unknown) => {
        if (scope !== this.scope()) return;
        this.busy.set(false);
        const status = error instanceof HttpErrorResponse ? error.status : 0;
        if (status === 404 || status === 409) {
          this.reset();
          this.retry();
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

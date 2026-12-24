import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Subject, catchError, map, of, startWith, switchMap } from 'rxjs';
import { GameArtwork } from '../../store/components/game-artwork/game-artwork';
import { formatMoney } from '../../store/store-presentation';
import { AdminGameService } from '../admin-game.service';
import { catalogError } from '../catalog-http';
import { Category, GameFilters, GameSort, GameStatus, GameSummary, Page } from '../catalog.models';
import { CategoryService } from '../category.service';

type ListState = { loading: true } | { loading: false; page: Page<GameSummary> } | { loading: false; error: string };

const statusLabelsVi: Record<GameStatus, string> = {
  [GameStatus.Draft]: 'Bản nháp',
  [GameStatus.Published]: 'Đang phát hành',
  [GameStatus.Archived]: 'Đã lưu trữ',
};

@Component({
  imports: [ReactiveFormsModule, RouterLink, GameArtwork],
  templateUrl: './game-list.html',
  styleUrl: './game-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GameList {
  private readonly api = inject(AdminGameService);
  private readonly fb = inject(FormBuilder);
  private readonly requests = new Subject<{ filters: GameFilters; page: number }>();
  protected readonly statuses = GameStatus;
  protected readonly statusLabels = statusLabelsVi;
  protected readonly sort = GameSort;
  protected readonly filters = this.fb.group({
    search: this.fb.nonNullable.control('', Validators.maxLength(200)),
    categoryId: this.fb.nonNullable.control(''),
    status: this.fb.control<GameStatus | null>(null),
    minPrice: this.fb.control<number | null>(null, Validators.min(0)),
    maxPrice: this.fb.control<number | null>(null, Validators.min(0)),
    sort: this.fb.nonNullable.control(GameSort.Newest),
  });
  private applied = this.filters.getRawValue();
  private currentPage = 1;
  protected readonly categoryOptions = toSignal(inject(CategoryService).list().pipe(
    map(categories => ({ categories, error: '' })),
    catchError(error => of({ categories: [], error: catalogError(error) })),
  ), { initialValue: { categories: [], error: '' } });
  protected readonly state = toSignal(this.requests.pipe(
    startWith({ filters: this.applied, page: 1 }),
    switchMap(({ filters, page }) => this.api.list(filters, page).pipe(
      map(value => ({ loading: false, page: value }) as ListState),
      catchError(error => of<ListState>({ loading: false, error: catalogError(error) })),
      startWith<ListState>({ loading: true }),
    )),
  ), { requireSync: true });

  protected readonly stats = computed(() => {
    const current = this.state();
    if (current.loading || 'error' in current) {
      return { total: 0, published: 0, free: 0, draftOrArchived: 0, ready: false };
    }
    if (current.page.summary) {
      return {
        total: current.page.summary.total,
        published: current.page.summary.published,
        free: current.page.summary.free,
        draftOrArchived: current.page.summary.draftOrArchived,
        ready: true,
      };
    }
    const items = current.page.items;
    const published = items.filter(game => game.status === GameStatus.Published).length;
    const free = items.filter(game => this.finalPrice(game) === 0).length;
    const draftOrArchived = items.filter(
      game => game.status === GameStatus.Draft || game.status === GameStatus.Archived,
    ).length;
    return {
      total: current.page.totalCount,
      published,
      free,
      draftOrArchived,
      ready: true,
    };
  });

  protected get invalidPriceRange(): boolean {
    const { minPrice, maxPrice } = this.filters.getRawValue();
    return minPrice !== null && maxPrice !== null && minPrice > maxPrice;
  }

  protected apply(): void {
    if (this.filters.invalid || this.invalidPriceRange) return;
    const filters = this.filters.getRawValue();
    this.applied = { ...filters, search: filters.search.trim() };
    this.goTo(1);
  }

  protected resetFilters(): void {
    this.filters.reset({
      search: '',
      categoryId: '',
      status: null,
      minPrice: null,
      maxPrice: null,
      sort: GameSort.Newest,
    });
    this.applied = this.filters.getRawValue();
    this.goTo(1);
  }

  protected goTo(page: number): void {
    this.currentPage = page;
    this.requests.next({ filters: this.applied, page });
  }

  protected retry(): void {
    this.goTo(this.currentPage);
  }

  protected finalPrice(game: GameSummary): number {
    if (game.price <= 0) return 0;
    const discount = Math.min(100, Math.max(0, game.discountPercent ?? 0));
    return Math.round(game.price * (100 - discount)) / 100;
  }

  protected isFree(game: GameSummary): boolean {
    return this.finalPrice(game) === 0;
  }

  protected hasDiscount(game: GameSummary): boolean {
    return game.price > 0 && (game.discountPercent ?? 0) > 0;
  }

  protected formatPrice(amount: number, currency: string): string {
    return formatMoney(amount.toFixed(2), currency);
  }

  protected categoriesOf(game: GameSummary): Category[] {
    const withCats = game as GameSummary & { categories?: Category[] };
    return Array.isArray(withCats.categories) ? withCats.categories.slice(0, 3) : [];
  }
}

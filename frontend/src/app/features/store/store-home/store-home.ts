import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, map, of, startWith, Subject, switchMap } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { Category, StoreCardGame, StoreGameDetails } from '../../../core/models/game-store.models';
import { GameStoreService } from '../../../core/services/game-store.service';
import { OwnedGamesStore } from '../../../core/services/owned-games-store';
import { WishlistStore } from '../../../core/services/wishlist-store';
import { GameArtwork } from '../components/game-artwork/game-artwork';
import { GameCard } from '../components/game-card/game-card';
import { gamePrice, storeError, toCards, vietnameseCategoryName } from '../store-presentation';

type HeroSlide = StoreCardGame & Pick<StoreGameDetails, 'bannerImageUrl'>;
type HomeGames = { heroes: HeroSlide[]; featured: StoreCardGame[]; recent: StoreCardGame[] };
type Result<T> = { loading: true } | { loading: false; data: T } | { loading: false; error: string };

const HERO_AUTO_ROTATE_MS = 5500;

@Component({
  imports: [RouterLink, GameArtwork, GameCard],
  templateUrl: './store-home.html',
  styleUrl: './store-home.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoreHome {
  private readonly api = inject(GameStoreService);
  private readonly auth = inject(AuthService);
  private readonly ownedStore = inject(OwnedGamesStore);
  private readonly destroyRef = inject(DestroyRef);
  private readonly retryGames = new Subject<void>();
  private readonly retryCategories = new Subject<void>();

  protected readonly categoryName = vietnameseCategoryName;
  protected readonly heroIndex = signal(0);
  protected readonly heroPaused = signal(false);

  protected readonly games = toSignal(this.retryGames.pipe(
    startWith(undefined),
    switchMap(() => this.api.list({ pageSize: 9 }).pipe(
      switchMap(page => this.api.detailsFor(page.items).pipe(
        map(details => {
          const cards = toCards(page.items, details);
          const heroes = cards.slice(0, 4).map(card => ({
            ...card,
            bannerImageUrl: details.get(card.id)?.bannerImageUrl ?? null,
          }));
          this.heroIndex.set(0);
          return {
            loading: false,
            data: {
              heroes,
              featured: cards.slice(0, 5),
              recent: cards.slice(5, 9),
            },
          } as const;
        }),
      )),
      catchError(error => of<Result<HomeGames>>({ loading: false, error: storeError(error, true) })),
      startWith<Result<HomeGames>>({ loading: true }),
    )),
  ), { requireSync: true });

  protected readonly heroSlides = computed<HeroSlide[]>(() => {
    const result = this.games();
    return 'data' in result ? result.data.heroes : [];
  });

  protected readonly activeHero = computed<HeroSlide | null>(() => {
    const slides = this.heroSlides();
    if (!slides.length) return null;
    const index = ((this.heroIndex() % slides.length) + slides.length) % slides.length;
    return slides[index];
  });

  protected readonly activeHeroPrice = computed(() => {
    const hero = this.activeHero();
    return hero ? gamePrice(hero) : null;
  });

  protected readonly activeHeroGenres = computed(() => {
    const hero = this.activeHero();
    if (!hero) return '';
    return hero.categories.slice(0, 2).map(vietnameseCategoryName).join(' · ');
  });

  protected readonly categories = toSignal(this.retryCategories.pipe(
    startWith(undefined),
    switchMap(() => this.api.categories().pipe(
      map(data => ({ loading: false, data }) as const),
      catchError(error => of<Result<Category[]>>({ loading: false, error: storeError(error, true) })),
      startWith<Result<Category[]>>({ loading: true }),
    )),
  ), { requireSync: true });

  constructor() {
    inject(WishlistStore).watchVisibleGames(computed(() => {
      const result = this.games();
      return 'data' in result ? [...result.data.featured, ...result.data.recent].map(game => game.id) : [];
    }));

    effect(() => {
      if (this.auth.verifiedSessionScope()) {
        this.ownedStore.ensureLoaded();
      }
    });

    const timer = setInterval(() => {
      if (this.heroPaused()) return;
      const total = this.heroSlides().length;
      if (total > 1) {
        this.heroIndex.update(index => (index + 1) % total);
      }
    }, HERO_AUTO_ROTATE_MS);
    this.destroyRef.onDestroy(() => clearInterval(timer));
  }

  protected prevHero(): void {
    const total = this.heroSlides().length;
    if (total > 1) {
      this.heroIndex.update(index => (index - 1 + total) % total);
    }
  }

  protected nextHero(): void {
    const total = this.heroSlides().length;
    if (total > 1) {
      this.heroIndex.update(index => (index + 1) % total);
    }
  }

  protected goToHero(index: number): void {
    this.heroIndex.set(index);
  }

  protected setHeroPaused(paused: boolean): void {
    this.heroPaused.set(paused);
  }

  protected categoryIcon(category: Category): string {
    const key = `${category.slug} ${category.name}`.toLowerCase();
    if (key.includes('action') || key.includes('hành động')) return '⚔️';
    if (key.includes('rpg') || key.includes('nhập vai')) return '🛡️';
    if (key.includes('adventure') || key.includes('phiêu lưu')) return '🧭';
    if (key.includes('strategy') || key.includes('chiến thuật')) return '♟️';
    if (key.includes('simulation') || key.includes('mô phỏng')) return '🎛️';
    if (key.includes('racing') || key.includes('đua xe')) return '🏎️';
    if (key.includes('sport') || key.includes('thể thao')) return '🏆';
    if (key.includes('horror') || key.includes('kinh dị')) return '👻';
    if (key.includes('puzzle') || key.includes('giải đố')) return '🧩';
    if (key.includes('shoot') || key.includes('bắn súng')) return '🎯';
    if (key.includes('open') || key.includes('thế giới mở')) return '🌍';
    if (key.includes('indie')) return '✨';
    return '🎮';
  }

  protected reloadGames(): void { this.retryGames.next(); }
  protected reloadCategories(): void { this.retryCategories.next(); }
}

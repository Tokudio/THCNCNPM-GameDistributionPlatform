import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { StoreCardGame } from '../../../../core/models/game-store.models';
import { OwnedGamesStore } from '../../../../core/services/owned-games-store';
import { WishlistButton } from '../../../wishlist/wishlist-button/wishlist-button';
import { cardArtwork, gamePrice, vietnameseCategoryName } from '../../store-presentation';
import { GameArtwork } from '../game-artwork/game-artwork';

@Component({
  selector: 'app-game-card',
  imports: [RouterLink, GameArtwork, WishlistButton],
  templateUrl: './game-card.html',
  styleUrl: './game-card.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GameCard {
  private readonly ownedStore = inject(OwnedGamesStore);
  readonly game = input.required<StoreCardGame>();
  readonly index = input(0);
  readonly compact = input(false);
  readonly vietnamese = input(false);
  protected readonly placeholder = computed(() => cardArtwork(this.index()));
  protected readonly price = computed(() => gamePrice(this.game()));
  protected readonly owned = computed(() => this.ownedStore.isOwned(this.game().id));
  protected readonly genres = computed(() => this.game().categories.slice(0, 2)
    .map(category => this.vietnamese() ? vietnameseCategoryName(category) : category.name).join(' · '));
}

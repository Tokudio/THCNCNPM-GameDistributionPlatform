import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { loginUrl } from '../../../core/auth/auth.guards';
import { WishlistStore } from '../../../core/services/wishlist-store';

@Component({
  selector: 'app-wishlist-button',
  templateUrl: './wishlist-button.html',
  styleUrl: './wishlist-button.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WishlistButton {
  private readonly wishlist = inject(WishlistStore);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  readonly gameId = input.required<string>();
  readonly gameTitle = input.required<string>();
  readonly variant = input<'text' | 'icon' | 'remove'>('text');
  readonly removed = output<void>();

  protected readonly signedIn = computed(() => this.wishlist.session() !== null);
  protected readonly state = computed(() => this.wishlist.entry(this.gameId()));
  protected readonly busy = computed(() => {
    const { membership, pending } = this.state();
    return this.signedIn() && (pending || membership === 'loading' || membership === 'unknown');
  });
  protected readonly disabled = computed(() =>
    this.busy() || (this.variant() === 'remove' && this.state().membership === 'not-saved'));
  protected readonly pressed = computed(() => {
    const { membership } = this.state();
    if (!this.signedIn() || this.variant() === 'remove') return null;
    if (membership === 'saved') return true;
    if (membership === 'not-saved') return false;
    return null;
  });
  protected readonly label = computed(() => {
    const title = this.gameTitle();
    if (!this.signedIn()) return `Sign in to save ${title} to your wishlist`;
    if (this.state().membership === 'error') return `Retry wishlist status for ${title}`;
    return this.variant() === 'remove' ? `Remove ${title} from your wishlist` : `Wishlist for ${title}`;
  });

  protected activate(): void {
    if (!this.signedIn()) {
      void this.router.navigateByUrl(loginUrl(this.router, this.router.url));
      return;
    }
    if (this.disabled()) return;
    if (this.state().membership === 'error') {
      this.wishlist.loadMembership(this.gameId()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe();
    } else {
      this.wishlist.toggle(this.gameId()).pipe(takeUntilDestroyed(this.destroyRef)).subscribe(saved => {
        if (!saved && this.variant() === 'remove') this.removed.emit();
      });
    }
  }
}

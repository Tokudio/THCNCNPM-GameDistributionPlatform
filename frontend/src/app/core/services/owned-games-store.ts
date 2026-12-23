import { effect, inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { UserLibraryService } from './user-library.service';

@Injectable({ providedIn: 'root' })
export class OwnedGamesStore {
  private readonly auth = inject(AuthService);
  private readonly library = inject(UserLibraryService);
  private readonly ownedIds = signal<ReadonlySet<string>>(new Set());
  private loadedScope: symbol | null = null;
  private activeRequest: Subscription | null = null;

  constructor() {
    effect(() => {
      const scope = this.auth.verifiedSessionScope();
      if (!scope || scope !== this.loadedScope) {
        this.activeRequest?.unsubscribe();
        this.activeRequest = null;
        this.loadedScope = null;
        this.ownedIds.set(new Set());
      }
    });
  }

  ensureLoaded(): void {
    const scope = this.auth.verifiedSessionScope();
    if (!scope || this.loadedScope === scope) return;

    this.loadedScope = scope;
    this.activeRequest?.unsubscribe();
    this.activeRequest = this.library.list('', 1, 50).subscribe({
      next: page => {
        if (this.auth.verifiedSessionScope() !== scope) return;
        this.ownedIds.set(new Set(page.items.map(item => item.gameId)));
      },
      error: () => {
        if (this.auth.verifiedSessionScope() === scope) {
          this.ownedIds.set(new Set());
        }
      },
    });
  }

  refreshIfLoaded(): void {
    const scope = this.auth.verifiedSessionScope();
    if (!scope || this.loadedScope !== scope) return;

    this.activeRequest?.unsubscribe();
    this.activeRequest = this.library.list('', 1, 50).subscribe({
      next: page => {
        if (this.auth.verifiedSessionScope() !== scope) return;
        this.ownedIds.set(new Set(page.items.map(item => item.gameId)));
      },
      error: () => {
        if (this.auth.verifiedSessionScope() === scope) {
          this.ownedIds.set(new Set());
        }
      },
    });
  }

  isOwned(gameId: string): boolean {
    return this.ownedIds().has(gameId);
  }
}


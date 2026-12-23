import { DestroyRef, effect, inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { WalletSummary } from '../models/wallet.models';
import { WalletApiService } from './wallet-api.service';

@Injectable({ providedIn: 'root' })
export class WalletBalanceStore {
  private readonly auth = inject(AuthService);
  private readonly api = inject(WalletApiService);
  private readonly summarySignal = signal<WalletSummary | null>(null);
  private readonly loadingSignal = signal(false);
  private readonly unavailableSignal = signal(false);

  private loadedScope: symbol | null = null;
  private activeRequest: Subscription | null = null;

  readonly summary = this.summarySignal.asReadonly();
  readonly loading = this.loadingSignal.asReadonly();
  readonly unavailable = this.unavailableSignal.asReadonly();

  constructor() {
    effect(() => {
      const scope = this.auth.verifiedSessionScope();
      if (!scope || scope !== this.loadedScope) {
        this.reset();
      }
    });

    inject(DestroyRef).onDestroy(() => {
      this.activeRequest?.unsubscribe();
      this.activeRequest = null;
    });
  }

  ensureLoaded(): void {
    const scope = this.auth.verifiedSessionScope();
    if (!scope || this.loadedScope === scope) return;
    this.fetch(scope);
  }

  refresh(): void {
    const scope = this.auth.verifiedSessionScope();
    if (!scope) {
      this.reset();
      return;
    }
    this.fetch(scope);
  }

  setSummary(value: WalletSummary): void {
    const scope = this.auth.verifiedSessionScope();
    if (!scope) return;
    this.loadedScope = scope;
    this.unavailableSignal.set(false);
    this.loadingSignal.set(false);
    this.summarySignal.set(value);
  }

  private fetch(scope: symbol): void {
    this.loadedScope = scope;
    this.activeRequest?.unsubscribe();
    this.loadingSignal.set(true);
    this.activeRequest = this.api.summary().subscribe({
      next: value => {
        if (this.auth.verifiedSessionScope() !== scope) return;
        this.summarySignal.set(value);
        this.unavailableSignal.set(false);
        this.loadingSignal.set(false);
      },
      error: () => {
        if (this.auth.verifiedSessionScope() !== scope) return;
        this.summarySignal.set(null);
        this.unavailableSignal.set(true);
        this.loadingSignal.set(false);
      },
    });
  }

  private reset(): void {
    this.activeRequest?.unsubscribe();
    this.activeRequest = null;
    this.loadedScope = null;
    this.summarySignal.set(null);
    this.unavailableSignal.set(false);
    this.loadingSignal.set(false);
  }
}


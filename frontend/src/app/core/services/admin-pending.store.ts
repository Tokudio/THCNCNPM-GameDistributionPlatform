import { DestroyRef, effect, inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { AdminPendingCounts } from '../models/admin.models';
import { AdminService } from './admin.service';

const EMPTY_COUNTS: AdminPendingCounts = {
  pendingTopupsCount: 0,
  pendingRefundsCount: 0,
  openSupportConversationsCount: 0,
};

@Injectable({ providedIn: 'root' })
export class AdminPendingStore {
  private readonly auth = inject(AuthService);
  private readonly api = inject(AdminService);
  private readonly countsSignal = signal<AdminPendingCounts>(EMPTY_COUNTS);
  private activeRequest: Subscription | null = null;

  readonly counts = this.countsSignal.asReadonly();

  constructor() {
    effect(() => {
      const user = this.auth.currentUser();
      if (!user || !user.roles.includes('Admin')) {
        this.reset();
      }
    });

    inject(DestroyRef).onDestroy(() => {
      this.activeRequest?.unsubscribe();
      this.activeRequest = null;
    });
  }

  refresh(): void {
    const user = this.auth.currentUser();
    if (!user || !user.roles.includes('Admin')) {
      this.reset();
      return;
    }

    this.activeRequest?.unsubscribe();
    this.activeRequest = this.api.pendingCounts().subscribe({
      next: counts => {
        if (!this.auth.currentUser()?.roles.includes('Admin')) return;
        this.countsSignal.set(counts);
      },
      error: () => {
        // Giữ nguyên số đếm cũ khi lỗi mạng tạm thời để không làm gián đoạn thao tác Admin.
      },
    });
  }

  setCounts(counts: AdminPendingCounts): void {
    if (!this.auth.currentUser()?.roles.includes('Admin')) return;
    this.countsSignal.set(counts);
  }

  private reset(): void {
    this.activeRequest?.unsubscribe();
    this.activeRequest = null;
    this.countsSignal.set(EMPTY_COUNTS);
  }
}


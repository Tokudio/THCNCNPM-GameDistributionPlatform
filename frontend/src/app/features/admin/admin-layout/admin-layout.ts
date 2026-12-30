import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { AdminPendingStore } from '../../../core/services/admin-pending.store';
import { ThemeToggle } from '../../../shared/theme-toggle/theme-toggle';
import { NotificationBell } from '../../notifications/notification-bell';
import { accountInitial } from '../admin-presentation';

interface AdminNavLink {
  path: string;
  label: string;
  icon: string;
  adminOnly?: boolean;
  badgeKey?: 'refunds' | 'topups' | 'support';
}

@Component({
  imports: [RouterLink, RouterLinkActive, RouterOutlet, ThemeToggle, NotificationBell],
  templateUrl: './admin-layout.html',
  styleUrl: './admin-layout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminLayout {
  protected readonly auth = inject(AuthService);
  protected readonly pendingStore = inject(AdminPendingStore);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly canViewAdmin = computed(() => this.auth.currentUser()?.roles.includes('Admin') === true);
  protected readonly open = signal(false);
  protected readonly initial = accountInitial;
  protected readonly links: AdminNavLink[] = [
    { path: '/admin', label: 'Tổng quan', icon: '▦' },
    { path: '/admin/games', label: 'Quản lý game', icon: '▤' },
    { path: '/admin/categories', label: 'Danh mục', icon: '◇' },
    { path: '/admin/orders', label: 'Đơn hàng', icon: '☰' },
    { path: '/admin/refunds', label: 'Hoàn tiền', icon: '↺', adminOnly: true, badgeKey: 'refunds' },
    { path: '/admin/wallet/topups', label: 'Quản lý nạp tiền', icon: '₫', adminOnly: true, badgeKey: 'topups' },
    { path: '/admin/users', label: 'Người dùng', icon: '◎' },
    { path: '/admin/support', label: 'Hỗ trợ', icon: '✉', badgeKey: 'support' },
  ];

  constructor() {
    if (this.canViewAdmin()) {
      this.pendingStore.refresh();
    }
    this.router.events
      .pipe(filter(event => event instanceof NavigationEnd), takeUntilDestroyed(this.destroyRef))
      .subscribe(() => {
        if (this.canViewAdmin()) {
          this.pendingStore.refresh();
        }
      });
  }

  protected badgeCount(key?: AdminNavLink['badgeKey']): number {
    if (!key) return 0;
    const counts = this.pendingStore.counts();
    if (key === 'refunds') return counts.pendingRefundsCount;
    if (key === 'topups') return counts.pendingTopupsCount;
    return counts.openSupportConversationsCount;
  }

  protected closeMenu(button: HTMLButtonElement): void {
    if (!this.open()) return;
    this.open.set(false);
    button.focus();
  }

  protected logout(): void {
    this.auth.logout();
    void this.router.navigate(['/login'], { replaceUrl: true });
  }
}

import { ChangeDetectionStrategy, Component, computed, effect, ElementRef, inject, output, signal, viewChild } from '@angular/core';
import { Router, RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../../../core/auth/auth.service';
import { WalletBalanceStore } from '../../../../core/services/wallet-balance-store';
import { ThemeToggle } from '../../../../shared/theme-toggle/theme-toggle';
import { NotificationBell } from '../../../notifications/notification-bell';
import { money } from '../../../wallet/wallet-presentation';

const headerText = {
  brand: 'Trang chủ GameVault',
  menu: 'Điều hướng',
  navigation: 'Điều hướng cửa hàng',
  home: 'Trang chủ',
  store: 'Cửa hàng',
  categories: 'Thể loại',
  quickSearch: 'Tìm nhanh trò chơi',
  search: 'Tìm kiếm trò chơi',
  searchInput: 'Tìm trò chơi theo tên',
  searchPlaceholder: 'Tìm trò chơi…',
  account: 'Tài khoản',
  admin: 'Quản trị',
  libraryShort: 'Thư viện',
  library: 'Thư viện của tôi',
  orders: 'Lịch sử đơn hàng',
  wishlist: 'Danh sách yêu thích',
  wallet: 'Ví của tôi',
  support: 'Hỗ trợ',
  profile: 'Hồ sơ của tôi',
  signOut: 'Đăng xuất',
  logIn: 'Đăng nhập',
  signUp: 'Đăng ký',
};

@Component({
  selector: 'app-store-header',
  imports: [RouterLink, RouterLinkActive, NotificationBell, ThemeToggle],
  templateUrl: './store-header.html',
  styleUrl: './store-header.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StoreHeader {
  protected readonly text = headerText;
  protected readonly auth = inject(AuthService);
  protected readonly router = inject(Router);
  protected readonly walletBalance = inject(WalletBalanceStore);
  protected readonly walletMoney = money;
  protected readonly open = signal(false);
  protected readonly accountOpen = signal(false);
  private readonly accountTrigger = viewChild<ElementRef<HTMLButtonElement>>('accountTrigger');
  protected readonly onCheckout = computed(() =>
    this.router.lastSuccessfulNavigation()?.finalUrl?.root.children['primary']?.segments[0]?.path === 'checkout');
  readonly signOut = output<void>();

  constructor() {
    effect(() => {
      this.router.lastSuccessfulNavigation();
      this.auth.currentUser();
      this.closeNavigation();
    });
    effect(() => {
      if (this.auth.verifiedSessionScope()) {
        this.walletBalance.ensureLoaded();
      }
    });
  }

  protected closeNavigation(focusTarget?: HTMLElement): void {
    this.open.set(false);
    this.accountOpen.set(false);
    focusTarget?.focus();
  }

  protected toggleNavigation(): void {
    this.accountOpen.set(false);
    this.open.update(open => !open);
  }

  protected closeMenu(event: Event, trigger: HTMLButtonElement): void {
    if (this.accountOpen()) {
      event.preventDefault();
      this.accountOpen.set(false);
      this.accountTrigger()?.nativeElement.focus();
    } else if (this.open()) {
      event.preventDefault();
      this.closeNavigation(trigger);
    }
  }

  protected closeAccountOnFocusOut(event: FocusEvent, account: HTMLElement): void {
    if (event.relatedTarget instanceof Node && !account.contains(event.relatedTarget)) {
      this.accountOpen.set(false);
    }
  }

  protected closeAccountOnOutsideClick(event: MouseEvent, account: HTMLElement, trigger: HTMLButtonElement): void {
    if (!this.accountOpen() || !(event.target instanceof Node) || account.contains(event.target)) return;
    this.accountOpen.set(false);
    const activeElement = account.ownerDocument.activeElement;
    if (account.contains(activeElement) || activeElement === account.ownerDocument.body) trigger.focus();
  }

  protected selectNavigation(menu: HTMLButtonElement, fallback?: HTMLButtonElement): void {
    this.closeNavigation(this.open() && menu.getClientRects().length ? menu : fallback);
  }

  protected triggerSignOut(event: MouseEvent, focusTarget?: HTMLElement): void {
    event.preventDefault();
    event.stopPropagation();
    this.closeNavigation(focusTarget);
    this.signOut.emit();
  }

  protected search(event: SubmitEvent, value: string, menu: HTMLButtonElement): void {
    event.preventDefault();
    this.selectNavigation(menu);
    void this.router.navigate(['/store/games'], { queryParams: { search: value.trim() || null } });
  }
}

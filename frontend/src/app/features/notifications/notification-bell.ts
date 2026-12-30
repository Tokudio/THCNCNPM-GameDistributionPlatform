import { ChangeDetectionStrategy, Component, DestroyRef, ElementRef, effect, inject, signal, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '../../core/auth/auth.service';
import { NotificationStore } from '../../core/services/notification-store';
import { SupportChatService } from '../../core/services/support-chat.service';
import { NotificationList } from './notification-list';

@Component({
  selector: 'app-notification-bell',
  imports: [RouterLink, NotificationList],
  templateUrl: './notification-bell.html',
  styleUrl: './notification-bell.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '(document:click)': 'closeOutside($event)', '(keydown.escape)': 'closeOnEscape($event)' },
})
export class NotificationBell {
  protected readonly store = inject(NotificationStore);
  protected readonly open = signal(false);
  private readonly auth = inject(AuthService);
  private readonly support = inject(SupportChatService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly trigger = viewChild.required<ElementRef<HTMLButtonElement>>('trigger');
  private releaseRealtime: (() => void) | null = null;

  constructor() {
    const router = inject(Router);
    effect(() => { router.lastSuccessfulNavigation(); this.open.set(false); });
    effect(() => {
      const scope = this.auth.verifiedSessionScope();
      const isAdmin = !!scope && this.auth.currentUser()?.roles.includes('Admin') === true;
      if (isAdmin && !this.releaseRealtime) {
        this.releaseRealtime = this.support.retainConnection();
      } else if (!isAdmin && this.releaseRealtime) {
        this.releaseRealtime();
        this.releaseRealtime = null;
      }
    });
    this.destroyRef.onDestroy(() => {
      this.releaseRealtime?.();
      this.releaseRealtime = null;
    });
  }

  protected toggle(): void {
    this.open.update(value => !value);
    if (this.open()) this.store.load();
  }

  protected closeOutside(event: MouseEvent): void {
    if (event.target instanceof Node && !this.host.contains(event.target)) this.open.set(false);
  }

  protected closeOnEscape(event: Event): void {
    if (!this.open()) return;
    event.stopPropagation();
    this.open.set(false);
    this.trigger().nativeElement.focus();
  }
}

import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NotificationStore } from '../../core/services/notification-store';
import { NotificationList } from './notification-list';

@Component({
  imports: [NotificationList],
  templateUrl: './notification-page.html',
  styleUrl: './notification-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationPage {
  protected readonly store = inject(NotificationStore);

  ngOnInit(): void { this.store.load(); }
}

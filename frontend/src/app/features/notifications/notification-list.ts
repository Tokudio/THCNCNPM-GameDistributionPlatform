import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { InAppNotification } from '../../core/services/notification-api.service';

@Component({
  selector: 'app-notification-list',
  imports: [DatePipe, RouterLink],
  templateUrl: './notification-list.html',
  styleUrl: './notification-list.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NotificationList {
  readonly items = input.required<readonly InAppNotification[]>();
  readonly disabled = input(false);
  readonly read = output<InAppNotification>();

  protected destination(item: InAppNotification): string | null {
    const url = item.targetUrl;
    return url && /^\/library\/[a-f\d]{8}(?:-[a-f\d]{4}){3}-[a-f\d]{12}$/i.test(url) && !/[\s]/.test(url)
      ? url : null;
  }
}

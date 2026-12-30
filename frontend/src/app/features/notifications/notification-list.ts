import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { InAppNotification } from '../../core/services/notification-api.service';

export interface NotificationDestination {
  readonly path: string;
  readonly queryParams?: Readonly<Record<string, string>>;
}

const GUID = '[a-f\\d]{8}(?:-[a-f\\d]{4}){3}-[a-f\\d]{12}';
const LIBRARY_RE = new RegExp(`^/library/${GUID}$`, 'i');
const ADMIN_TOPUP_RE = new RegExp(`^/admin/wallet/topups(?:/${GUID})?$`, 'i');
const ADMIN_SUPPORT_RE = new RegExp(`^/admin/support(?:\\?conversationId=(${GUID}))?$`, 'i');
const STATIC_PATHS = new Set(['/wallet', '/orders']);

export function parseNotificationDestination(url: string | null): NotificationDestination | null {
  if (!url || /\s/.test(url)) return null;
  if (LIBRARY_RE.test(url) || ADMIN_TOPUP_RE.test(url) || STATIC_PATHS.has(url)) {
    return { path: url };
  }
  const supportMatch = ADMIN_SUPPORT_RE.exec(url);
  if (supportMatch) {
    return supportMatch[1]
      ? { path: '/admin/support', queryParams: { conversationId: supportMatch[1] } }
      : { path: '/admin/support' };
  }
  return null;
}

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

  protected destination(item: InAppNotification): NotificationDestination | null {
    return parseNotificationDestination(item.targetUrl);
  }
}

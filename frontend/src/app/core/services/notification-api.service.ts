import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { timeout } from 'rxjs';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';

export interface InAppNotification {
  readonly id: string;
  readonly type: number;
  readonly title: string;
  readonly message: string;
  readonly targetUrl: string | null;
  readonly isRead: boolean;
  readonly createdAtUtc: string;
  readonly readAtUtc: string | null;
}

interface NotificationPage {
  readonly items: readonly InAppNotification[];
  readonly nextCursor: string | null;
}

function authenticated() {
  return { context: new HttpContext().set(REQUIRES_AUTH, true) };
}

@Injectable({ providedIn: 'root' })
export class NotificationApiService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_BASE}/notifications`;

  list(cursor: string | null) {
    const params = cursor ? new HttpParams().set('cursor', cursor) : undefined;
    return this.http.get<NotificationPage>(this.url, { ...authenticated(), params }).pipe(timeout(10_000));
  }

  unreadCount() {
    return this.http.get<{ count: number }>(`${this.url}/unread-count`, authenticated()).pipe(timeout(10_000));
  }

  markRead(id: string) {
    return this.http.patch<InAppNotification>(`${this.url}/${encodeURIComponent(id)}/read`, null, authenticated()).pipe(timeout(10_000));
  }

  markAllRead() {
    return this.http.post<void>(`${this.url}/read-all`, null, authenticated()).pipe(timeout(10_000));
  }
}

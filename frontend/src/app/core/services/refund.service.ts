import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';
import { Page } from '../models/game-store.models';
import { RefundRequest, RefundRequestStatus } from '../models/refund.models';

const authContext = () => ({ context: new HttpContext().set(REQUIRES_AUTH, true) });

@Injectable({ providedIn: 'root' })
export class RefundService {
  private readonly http = inject(HttpClient);

  createForOrder(orderId: string, reason: string): Observable<RefundRequest> {
    return this.http.post<RefundRequest>(
      `${API_BASE}/orders/${encodeURIComponent(orderId)}/refund-requests`,
      { reason },
      authContext(),
    );
  }

  listMine(pageNumber = 1, pageSize = 12): Observable<Page<RefundRequest>> {
    const params = new HttpParams()
      .set('pageNumber', pageNumber)
      .set('pageSize', pageSize);
    return this.http.get<Page<RefundRequest>>(`${API_BASE}/refund-requests/my`, { params, ...authContext() });
  }

  listAdmin(
    pageNumber = 1,
    pageSize = 20,
    status: RefundRequestStatus | null = null,
    search = '',
  ): Observable<Page<RefundRequest>> {
    let params = new HttpParams()
      .set('pageNumber', pageNumber)
      .set('pageSize', pageSize);
    if (status !== null) params = params.set('status', status);
    const trimmed = search.trim();
    if (trimmed) params = params.set('search', trimmed);
    return this.http.get<Page<RefundRequest>>(`${API_BASE}/admin/refund-requests`, { params, ...authContext() });
  }

  approve(id: string, adminNote?: string | null): Observable<RefundRequest> {
    const body = adminNote && adminNote.trim() ? { adminNote: adminNote.trim() } : {};
    return this.http.post<RefundRequest>(
      `${API_BASE}/admin/refund-requests/${encodeURIComponent(id)}/approve`,
      body,
      authContext(),
    );
  }

  reject(id: string, adminNote: string): Observable<RefundRequest> {
    return this.http.post<RefundRequest>(
      `${API_BASE}/admin/refund-requests/${encodeURIComponent(id)}/reject`,
      { adminNote: adminNote.trim() },
      authContext(),
    );
  }
}


import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { forkJoin, map, of } from 'rxjs';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';
import { Page } from '../models/game-store.models';
import { WishlistItem, WishlistMembership, WishlistStatusResponse } from '../models/wishlist.models';

const PAGE_SIZE = 12;
const BATCH_SIZE = 50;

export function wishlistGameIds(ids: readonly string[]): string[] {
  return [...new Set(ids.map(id => id.toLowerCase()).filter(id =>
    /^[a-f0-9]{8}(?:-[a-f0-9]{4}){3}-[a-f0-9]{12}$/.test(id) &&
    id !== '00000000-0000-0000-0000-000000000000'))];
}

@Injectable({ providedIn: 'root' })
export class WishlistService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_BASE}/wishlist/my`;

  getMyWishlist(pageNumber = 1) {
    const params = new HttpParams().set('pageNumber', pageNumber).set('pageSize', PAGE_SIZE);
    return this.http.get<Page<WishlistItem>>(this.url, { ...this.options(), params });
  }

  getMembership(gameId: string) {
    return this.http.get<WishlistMembership>(this.itemUrl(gameId), this.options());
  }

  getBatchStatus(gameIds: readonly string[]) {
    const ids = wishlistGameIds(gameIds);
    if (!ids.length) return of<WishlistStatusResponse>({ savedGameIds: [] });
    const requests = [];
    for (let start = 0; start < ids.length; start += BATCH_SIZE) {
      const params = new HttpParams().appendAll({ gameIds: ids.slice(start, start + BATCH_SIZE) });
      requests.push(this.http.get<WishlistStatusResponse>(`${this.url}/status`, { ...this.options(), params }));
    }
    return forkJoin(requests).pipe(map(parts => ({ savedGameIds: parts.flatMap(part => part.savedGameIds) })));
  }

  addWishlist(gameId: string) {
    return this.http.post<WishlistMembership>(this.itemUrl(gameId), null, this.options());
  }

  removeWishlist(gameId: string) {
    return this.http.delete<void>(this.itemUrl(gameId), this.options());
  }

  private itemUrl(gameId: string) { return `${this.url}/${encodeURIComponent(gameId)}`; }

  private options() {
    return { context: new HttpContext().set(REQUIRES_AUTH, true), timeout: 15_000 };
  }
}

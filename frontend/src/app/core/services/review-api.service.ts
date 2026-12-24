import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, timeout } from 'rxjs';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';

export interface Review {
  id: string;
  gameId: string;
  displayName: string;
  rating: number;
  comment: string | null;
  isMine: boolean;
  createdAtUtc: string;
  updatedAtUtc: string | null;
  isHidden?: boolean;
  moderationNote?: string | null;
  moderatedAt?: string | null;
}

export interface ReviewPage {
  items: Review[];
  totalPages: number;
}

export interface RatingSummary {
  averageRating: number;
  totalReviews: number;
}

export interface ReviewRequest {
  rating: number;
  comment: string | null;
}

function isReview(review: Review | null, game: string): review is Review {
  return !!review && typeof review.id === 'string' && review.gameId === game &&
    typeof review.displayName === 'string' && typeof review.isMine === 'boolean' &&
    Number.isInteger(review.rating) && review.rating >= 1 && review.rating <= 5 &&
    (review.comment === null || typeof review.comment === 'string') &&
    typeof review.createdAtUtc === 'string' && Number.isFinite(Date.parse(review.createdAtUtc)) &&
    (review.updatedAtUtc === null ||
      (typeof review.updatedAtUtc === 'string' && Number.isFinite(Date.parse(review.updatedAtUtc))));
}

@Injectable({ providedIn: 'root' })
export class ReviewApiService {
  private readonly http = inject(HttpClient);

  list(game: string, page: number) {
    return this.http.get<ReviewPage>(this.url(game), {
      context: this.context(), params: { pageNumber: page },
    }).pipe(timeout(10000), map(page => {
      if (!Array.isArray(page?.items) || !page.items.every(review => isReview(review, game)) ||
        !Number.isInteger(page.totalPages) || page.totalPages < 0 || (page.totalPages === 0 && page.items.length > 0)) {
        throw new Error('Invalid review list response.');
      }
      return page;
    }));
  }

  summary(game: string) {
    return this.http.get<RatingSummary>(this.url(game) + '/summary').pipe(timeout(10000), map(summary => {
      if (!summary || !Number.isInteger(summary.totalReviews) || summary.totalReviews < 0 ||
        !Number.isFinite(summary.averageRating) ||
        (summary.totalReviews === 0 ? summary.averageRating !== 0 : summary.averageRating < 1 || summary.averageRating > 5)) {
        throw new Error('Invalid review summary response.');
      }
      return summary;
    }));
  }

  mine(game: string) {
    return this.http.get<Review>(this.url(game) + '/my', {
      context: this.context(), observe: 'response',
    }).pipe(timeout(10000), map(response => {
      if (response.status === 204) return null;
      if (!isReview(response.body, game) || !response.body.isMine) throw new Error('Invalid own review response.');
      return response.body;
    }));
  }

  save(game: string, review: string | undefined, request: ReviewRequest) {
    const options = { context: this.context() };
    return (review
      ? this.http.put<Review>(this.url(game, review), request, options)
      : this.http.post<Review>(this.url(game), request, options)).pipe(timeout(10000));
  }

  delete(game: string, review: string) {
    return this.http.delete<void>(this.url(game, review), { context: this.context() }).pipe(timeout(10000));
  }

  hideReview(reviewId: string, reason: string | null) {
    return this.http.post<Review>(
      `${API_BASE}/admin/reviews/${encodeURIComponent(reviewId)}/hide`,
      { reason: reason?.trim() || null },
      { context: this.context() },
    ).pipe(timeout(10000));
  }

  restoreReview(reviewId: string) {
    return this.http.post<Review>(
      `${API_BASE}/admin/reviews/${encodeURIComponent(reviewId)}/restore`,
      {},
      { context: this.context() },
    ).pipe(timeout(10000));
  }

  private url(game: string, review?: string) {
    const root = `${API_BASE}/games/${encodeURIComponent(game)}/reviews`;
    return review ? `${root}/${encodeURIComponent(review)}` : root;
  }

  private context() {
    return new HttpContext().set(REQUIRES_AUTH, true);
  }
}

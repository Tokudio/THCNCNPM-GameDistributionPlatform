import { HttpClient, HttpContext } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { timeout } from 'rxjs';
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

@Injectable({ providedIn: 'root' })
export class ReviewApiService {
  private readonly http = inject(HttpClient);

  list(game: string, page: number) {
    return this.http.get<ReviewPage>(this.url(game), {
      context: this.context(), params: { pageNumber: page },
    }).pipe(timeout(10000));
  }

  summary(game: string) {
    return this.http.get<RatingSummary>(this.url(game) + '/summary').pipe(timeout(10000));
  }

  mine(game: string) {
    return this.http.get<Review | null>(this.url(game) + '/my', { context: this.context() }).pipe(timeout(10000));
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

  private url(game: string, review?: string) {
    const root = `${API_BASE}/games/${encodeURIComponent(game)}/reviews`;
    return review ? `${root}/${encodeURIComponent(review)}` : root;
  }

  private context() {
    return new HttpContext().set(REQUIRES_AUTH, true);
  }
}

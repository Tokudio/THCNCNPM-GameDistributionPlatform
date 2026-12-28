import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { tap } from 'rxjs';
import { API_BASE, REQUIRES_AUTH } from './auth-api';
import { AuthService } from './auth.service';

const SENTINEL_ORIGIN = 'https://same-origin.invalid';
const PUBLIC_AUTH_PATHS = new Set([
  '/auth/login',
  '/auth/register',
  '/auth/forgot-password',
  '/auth/reset-password',
]);

export function shouldAttachBearerToken(requestUrl: string, apiBase = API_BASE): boolean {
  const normalizedBase = apiBase.trim().replace(/\/+$/, '');
  if (!normalizedBase || !requestUrl.startsWith(`${normalizedBase}/`)) {
    return false;
  }

  let baseUrl: URL;
  let targetUrl: URL;
  try {
    baseUrl = new URL(normalizedBase, SENTINEL_ORIGIN);
    targetUrl = new URL(requestUrl, SENTINEL_ORIGIN);
  } catch {
    return false;
  }

  if (targetUrl.origin !== baseUrl.origin) {
    return false;
  }

  const basePath = baseUrl.pathname.toLowerCase().replace(/\/+$/, '');
  const targetPath = targetUrl.pathname.toLowerCase().replace(/\/+$/, '');
  if (!targetPath.startsWith(`${basePath}/`)) {
    return false;
  }

  const relativePath = targetPath.slice(basePath.length);
  return !PUBLIC_AUTH_PATHS.has(relativePath);
}

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  if (!request.context.get(REQUIRES_AUTH) || !shouldAttachBearerToken(request.url)) {
    return next(request);
  }

  const auth = inject(AuthService);
  const accessToken = auth.getAccessToken();
  if (!accessToken) {
    return next(request);
  }

  return next(request.clone({ setHeaders: { Authorization: `Bearer ${accessToken}` } })).pipe(
    tap({
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 401) {
          auth.rejectToken(accessToken);
        }
      },
    }),
  );
};

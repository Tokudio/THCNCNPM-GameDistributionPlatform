import { HttpContextToken } from '@angular/common/http';
import { environment } from '../../../environments/environment';

export function normalizeApiOrigin(raw: string): string {
  const trimmed = raw.trim().replace(/\/+$/, '');
  if (!trimmed) return '';
  return trimmed.replace(/\/api\/v1$/i, '');
}

export const API_ORIGIN = normalizeApiOrigin(environment.apiBaseUrl);
export const API_BASE = `${API_ORIGIN}/api/v1`;
export const SUPPORT_HUB_URL = `${API_ORIGIN}/hubs/support-chat`;

export function resolveBackendUrl(path: string): string {
  if (!API_ORIGIN) return path;
  return `${API_ORIGIN}${path.startsWith('/') ? path : `/${path}`}`;
}

export const AUTH_API = {
  register: `${API_BASE}/auth/register`,
  login: `${API_BASE}/auth/login`,
  me: `${API_BASE}/auth/me`,
  profile: `${API_BASE}/auth/profile`,
  changePassword: `${API_BASE}/auth/change-password`,
  forgotPassword: `${API_BASE}/auth/forgot-password`,
  resetPassword: `${API_BASE}/auth/reset-password`,
};

export const REQUIRES_AUTH = new HttpContextToken(() => false);

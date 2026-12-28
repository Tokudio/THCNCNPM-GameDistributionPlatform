#!/usr/bin/env node
/**
 * Generates src/environments/environment.production.ts from Vercel/CI environment variables
 * before running `ng build --configuration production`.
 *
 * Supported environment variables (in priority order):
 *   1. GAMEVAULT_API_BASE_URL  (recommended on Vercel Dashboard)
 *   2. API_BASE_URL            (fallback alias)
 *
 * When neither variable is set, writes apiBaseUrl: '' (safe relative paths /api/v1 & /hubs/support-chat).
 */

import { writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptDir = dirname(fileURLToPath(import.meta.url));
const targetPath = resolve(scriptDir, '../src/environments/environment.production.ts');

function normalizeApiBaseUrl(raw) {
  const trimmed = (raw ?? '').trim();
  if (!trimmed) return '';

  if (/[\u0000-\u001f\u007f]/.test(trimmed)) {
    throw new Error('GAMEVAULT_API_BASE_URL contains invalid control characters.');
  }

  let parsed;
  try {
    parsed = new URL(trimmed);
  } catch {
    throw new Error(
      `Invalid GAMEVAULT_API_BASE_URL "${trimmed}". Expected a full http(s) URL such as "https://api.example.com".`,
    );
  }

  if (parsed.protocol !== 'https:' && parsed.protocol !== 'http:') {
    throw new Error(`Unsupported protocol "${parsed.protocol}" in GAMEVAULT_API_BASE_URL. Use https:// or http://.`);
  }
  if (parsed.username || parsed.password) {
    throw new Error('GAMEVAULT_API_BASE_URL must not contain embedded credentials.');
  }

  // Strip trailing slashes and an accidental trailing /api/v1 so callers never double-prefix /api/v1/api/v1.
  const normalizedPath = parsed.pathname.replace(/\/+$/, '').replace(/\/api\/v1$/i, '');
  return `${parsed.origin}${normalizedPath}`;
}

const rawValue = process.env.GAMEVAULT_API_BASE_URL ?? process.env.API_BASE_URL ?? '';
const apiBaseUrl = normalizeApiBaseUrl(rawValue);

const content = `export const environment: {
  readonly production: boolean;
  readonly apiBaseUrl: string;
} = {
  production: true,
  apiBaseUrl: ${JSON.stringify(apiBaseUrl)},
};
`;

writeFileSync(targetPath, content, 'utf8');

if (apiBaseUrl) {
  console.log(`[vercel-env] Configured production apiBaseUrl -> ${apiBaseUrl}`);
} else {
  console.log('[vercel-env] GAMEVAULT_API_BASE_URL not set; using relative API paths (/api/v1).');
}


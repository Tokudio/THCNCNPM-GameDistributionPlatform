import { DOCUMENT } from '@angular/common';
import { computed, effect, inject, Injectable, signal } from '@angular/core';

export type AppTheme = 'dark' | 'light';

export const THEME_STORAGE_KEY = 'gamevault_theme';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly document = inject(DOCUMENT);
  private readonly themeSignal = signal<AppTheme>(this.readInitialTheme());

  readonly theme = this.themeSignal.asReadonly();
  readonly isDark = computed(() => this.themeSignal() === 'dark');
  readonly isLight = computed(() => this.themeSignal() === 'light');

  constructor() {
    this.applyToDocument(this.themeSignal());
    effect(() => {
      this.applyToDocument(this.themeSignal());
    });
  }

  setTheme(theme: AppTheme): void {
    const normalized: AppTheme = theme === 'light' ? 'light' : 'dark';
    this.themeSignal.set(normalized);
    this.applyToDocument(normalized);
    this.persistTheme(normalized);
  }

  toggle(): void {
    this.setTheme(this.themeSignal() === 'dark' ? 'light' : 'dark');
  }

  private readInitialTheme(): AppTheme {
    try {
      const stored = this.document.defaultView?.localStorage?.getItem(THEME_STORAGE_KEY);
      if (stored === 'light' || stored === 'dark') {
        return stored;
      }
    } catch {
      // Storage may be unavailable in restricted contexts or unit tests.
    }
    return 'dark';
  }

  private persistTheme(theme: AppTheme): void {
    try {
      this.document.defaultView?.localStorage?.setItem(THEME_STORAGE_KEY, theme);
    } catch {
      // Ignore storage write errors gracefully.
    }
  }

  private applyToDocument(theme: AppTheme): void {
    const root = this.document.documentElement;
    if (!root) return;
    root.dataset['theme'] = theme;
    root.style.colorScheme = theme;
  }
}


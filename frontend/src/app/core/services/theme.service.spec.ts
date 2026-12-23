import { DOCUMENT } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { AdminLayout } from '../../features/admin/admin-layout/admin-layout';
import { AuthLayout } from '../../features/auth/auth-layout';
import { StoreHeader } from '../../features/store/components/store-header/store-header';
import { ThemeToggle } from '../../shared/theme-toggle/theme-toggle';
import { THEME_STORAGE_KEY, ThemeService } from './theme.service';
import { WalletBalanceStore } from './wallet-balance-store';

describe('ThemeService & ThemeToggle', () => {
  beforeEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
  });

  afterEach(() => {
    localStorage.clear();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.style.colorScheme = '';
    vi.restoreAllMocks();
  });

  it('defaults to dark mode when storage is empty and syncs document root attributes', () => {
    TestBed.configureTestingModule({});
    const service = TestBed.inject(ThemeService);

    expect(service.theme()).toBe('dark');
    expect(service.isDark()).toBe(true);
    expect(service.isLight()).toBe(false);
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
  });

  it('toggles between dark and light, persists to localStorage, and updates documentElement', () => {
    TestBed.configureTestingModule({});
    const service = TestBed.inject(ThemeService);

    service.toggle();
    expect(service.theme()).toBe('light');
    expect(service.isLight()).toBe(true);
    expect(service.isDark()).toBe(false);
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('light');
    expect(document.documentElement.dataset['theme']).toBe('light');
    expect(document.documentElement.style.colorScheme).toBe('light');

    service.toggle();
    expect(service.theme()).toBe('dark');
    expect(localStorage.getItem(THEME_STORAGE_KEY)).toBe('dark');
    expect(document.documentElement.dataset['theme']).toBe('dark');
    expect(document.documentElement.style.colorScheme).toBe('dark');
  });

  it('restores light theme from localStorage on initialization', () => {
    localStorage.setItem(THEME_STORAGE_KEY, 'light');
    TestBed.configureTestingModule({});
    const service = TestBed.inject(ThemeService);

    expect(service.theme()).toBe('light');
    expect(service.isLight()).toBe(true);
    expect(document.documentElement.dataset['theme']).toBe('light');
    expect(document.documentElement.style.colorScheme).toBe('light');
  });

  it('handles storage errors gracefully without throwing', () => {
    const fakeDocument = {
      documentElement: document.documentElement,
      defaultView: {
        get localStorage(): Storage {
          throw new Error('Blocked storage');
        },
      },
    };
    TestBed.configureTestingModule({
      providers: [{ provide: DOCUMENT, useValue: fakeDocument }],
    });

    const service = TestBed.inject(ThemeService);
    expect(service.theme()).toBe('dark');
    expect(() => service.toggle()).not.toThrow();
    expect(service.theme()).toBe('light');
  });

  it('renders ThemeToggle with dynamic Vietnamese aria-label and switches icons on click', () => {
    TestBed.configureTestingModule({});
    const fixture = TestBed.createComponent(ThemeToggle);
    fixture.detectChanges();

    const button = fixture.nativeElement.querySelector('button.theme-toggle') as HTMLButtonElement;
    expect(button).not.toBeNull();
    expect(button.getAttribute('aria-label')).toBe('Chuyển sang chế độ sáng');
    expect(button.getAttribute('title')).toBe('Chuyển sang chế độ sáng');
    expect(button.querySelector('svg.sun')).not.toBeNull();

    button.click();
    fixture.detectChanges();

    expect(button.getAttribute('aria-label')).toBe('Chuyển sang chế độ tối');
    expect(button.getAttribute('title')).toBe('Chuyển sang chế độ tối');
    expect(button.querySelector('svg.moon')).not.toBeNull();
    expect(document.documentElement.dataset['theme']).toBe('light');
  });

  it('renders working ThemeToggle inside StoreHeader, AuthLayout, and AdminLayout', () => {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: WalletBalanceStore,
          useValue: { summary: () => null, ensureLoaded: () => undefined, refresh: () => undefined, setSummary: () => undefined },
        },
      ],
    });

    const theme = TestBed.inject(ThemeService);

    // 1. StoreHeader (dark -> light)
    const headerFixture = TestBed.createComponent(StoreHeader);
    headerFixture.detectChanges();
    const headerToggle = headerFixture.nativeElement.querySelector('app-theme-toggle button') as HTMLButtonElement;
    expect(headerToggle).not.toBeNull();
    headerToggle.click();
    headerFixture.detectChanges();
    expect(theme.theme()).toBe('light');

    // 2. AuthLayout (light -> dark)
    const authFixture = TestBed.createComponent(AuthLayout);
    authFixture.detectChanges();
    const authToggle = authFixture.nativeElement.querySelector('app-theme-toggle button') as HTMLButtonElement;
    expect(authToggle).not.toBeNull();
    authToggle.click();
    authFixture.detectChanges();
    expect(theme.theme()).toBe('dark');

    // 3. AdminLayout (dark -> light)
    const adminFixture = TestBed.createComponent(AdminLayout);
    adminFixture.detectChanges();
    const adminToggle = adminFixture.nativeElement.querySelector('app-theme-toggle button') as HTMLButtonElement;
    expect(adminToggle).not.toBeNull();
    adminToggle.click();
    adminFixture.detectChanges();
    expect(theme.theme()).toBe('light');
  });
});


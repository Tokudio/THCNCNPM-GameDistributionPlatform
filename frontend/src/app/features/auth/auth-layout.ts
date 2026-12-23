import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map, startWith } from 'rxjs';
import { ThemeToggle } from '../../shared/theme-toggle/theme-toggle';

type AuthMode = 'login' | 'register' | 'forgot';

function detectMode(url: string): AuthMode {
  if (url.startsWith('/register')) return 'register';
  if (url.startsWith('/forgot-password')) return 'forgot';
  return 'login';
}

@Component({
  imports: [RouterLink, RouterOutlet, ThemeToggle],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './auth-layout.html',
  styleUrl: './auth-layout.scss',
})
export class AuthLayout {
  private readonly router = inject(Router);
  protected readonly mode = toSignal(
    this.router.events.pipe(
      filter((event): event is NavigationEnd => event instanceof NavigationEnd),
      map(() => detectMode(this.router.url)),
      startWith(detectMode(this.router.url)),
    ),
    { initialValue: detectMode(this.router.url) },
  );
}

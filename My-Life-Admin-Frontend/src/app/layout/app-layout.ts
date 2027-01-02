import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  ActivatedRoute,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { AuthDialogs } from '../auth/auth-dialogs';
import { AuthTokenService } from '../auth/auth-token.service';
import { ChatWidget } from '../chat/chat-widget';
import { LoginModal } from '../login/login-modal';
import { ForgotPasswordModal } from '../password-reset/forgot-password-modal';
import { ResetPasswordModal } from '../password-reset/reset-password-modal';
import { RegisterModal } from '../register/register-modal';

const resetFragmentPrefix = 'reset=';

const navIcons: Record<string, string> = {
  dashboard:
    'M2.25 12l8.95-8.95a1.13 1.13 0 011.6 0L21.75 12M4.5 9.75v10.13c0 .62.5 1.12 1.13 1.12H9.75v-4.88c0-.62.5-1.12 1.13-1.12h2.24c.63 0 1.13.5 1.13 1.12V21h4.12c.63 0 1.13-.5 1.13-1.12V9.75',
  documents:
    'M19.5 14.25v-2.63a3.38 3.38 0 00-3.38-3.37h-1.5a1.13 1.13 0 01-1.12-1.13v-1.5a3.38 3.38 0 00-3.38-3.37H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.63c-.63 0-1.13.5-1.13 1.13v17.25c0 .62.5 1.12 1.13 1.12h12.75c.62 0 1.12-.5 1.12-1.12V11.25a9 9 0 00-9-9z',
  events:
    'M6.75 3v2.25M17.25 3v2.25M3 18.75V7.5a2.25 2.25 0 012.25-2.25h13.5A2.25 2.25 0 0121 7.5v11.25m-18 0A2.25 2.25 0 005.25 21h13.5A2.25 2.25 0 0021 18.75m-18 0v-7.5A2.25 2.25 0 015.25 9h13.5A2.25 2.25 0 0121 11.25v7.5',
  prices:
    'M9.57 3H5.25A2.25 2.25 0 003 5.25v4.32c0 .6.24 1.17.66 1.59l9.58 9.58a2.25 2.25 0 003.18 0l4.32-4.32a2.25 2.25 0 000-3.18l-9.58-9.58A2.25 2.25 0 009.57 3zM6.75 6.75h.01',
  settings:
    'M10.5 6h9.75M10.5 6a1.5 1.5 0 11-3 0m3 0a1.5 1.5 0 10-3 0M3.75 6H7.5m3 12h9.75m-9.75 0a1.5 1.5 0 01-3 0m3 0a1.5 1.5 0 00-3 0m-3.75 0H7.5m9-6h3.75m-3.75 0a1.5 1.5 0 01-3 0m3 0a1.5 1.5 0 00-3 0m-9.75 0h9.75',
};

export interface NavLink {
  path: string;
  label: string;
  icon: string;
}

@Component({
  selector: 'app-layout',
  imports: [
    RouterOutlet,
    RouterLink,
    RouterLinkActive,
    LoginModal,
    RegisterModal,
    ForgotPasswordModal,
    ResetPasswordModal,
    ChatWidget,
  ],
  templateUrl: './app-layout.html',
})
export class AppLayout {
  private readonly router = inject(Router);
  private readonly tokenService = inject(AuthTokenService);

  readonly status = input('');
  readonly themeError = input<string | null>(null);

  protected readonly isLoggedIn = this.tokenService.isLoggedIn;
  protected readonly dialogs = inject(AuthDialogs);
  protected readonly resetToken = signal('');

  protected readonly userName = computed(() => {
    if (!this.isLoggedIn()) {
      return null;
    }

    return this.tokenService.getUserName();
  });

  // Only configured, navigable routes get a link, so there are never dead links.
  // Guarded routes are only listed for logged-in users.
  protected readonly navLinks = computed<NavLink[]>(() =>
    this.router.config
      .filter((r) => r.path && !r.redirectTo && !r.path.includes('*') && !r.path.includes(':'))
      .filter((r) => !r.canActivate?.length || this.isLoggedIn())
      .map((r) => ({
        path: r.path as string,
        label: typeof r.title === 'string' ? r.title : this.toLabel(r.path as string),
        icon: navIcons[r.path as string] ?? '',
      })),
  );

  protected readonly currentYear = new Date().getFullYear();

  constructor() {
    inject(ActivatedRoute)
      .fragment.pipe(takeUntilDestroyed())
      .subscribe((fragment) => {
        if (fragment?.startsWith(resetFragmentPrefix)) {
          this.openPasswordReset(fragment.slice(resetFragmentPrefix.length));
        }
      });
  }

  protected onPasswordChanged(): void {
    this.tokenService.clearToken();
    this.dialogs.open('login', 'Your password has been changed. Log in with the new one.');
  }

  protected onLoggedIn(): void {
    void this.router.navigateByUrl(this.dialogs.finishLogin());
  }

  protected logout(): void {
    this.tokenService.clearToken();
    this.router.navigateByUrl('/');
  }

  // Removes the token from the address bar and the history.
  private openPasswordReset(token: string): void {
    this.resetToken.set(token);
    this.dialogs.open('reset');
    void this.router.navigateByUrl('/', { replaceUrl: true });
  }

  private toLabel(path: string): string {
    const text = path.replace(/[-/]+/g, ' ').trim();
    return text.charAt(0).toUpperCase() + text.slice(1);
  }
}

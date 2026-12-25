import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  ActivatedRoute,
  Router,
  RouterLink,
  RouterLinkActive,
  RouterOutlet,
} from '@angular/router';
import { AuthTokenService } from '../auth/auth-token.service';
import { ChatWidget } from '../chat/chat-widget';
import { LoginModal } from '../login/login-modal';
import { ForgotPasswordModal } from '../password-reset/forgot-password-modal';
import { ResetPasswordModal } from '../password-reset/reset-password-modal';
import { RegisterModal } from '../register/register-modal';

const resetFragmentPrefix = 'reset=';

export interface NavLink {
  path: string;
  label: string;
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
  protected readonly showLogin = signal(false);
  protected readonly showRegister = signal(false);
  protected readonly showForgotPassword = signal(false);
  protected readonly resetToken = signal<string | null>(null);
  protected readonly loginNotice = signal<string | null>(null);
  protected readonly menuOpen = signal(false);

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

  protected closeLogin(): void {
    this.showLogin.set(false);
    this.loginNotice.set(null);
  }

  protected switchToForgotPassword(): void {
    this.resetToken.set(null);
    this.closeLogin();
    this.showForgotPassword.set(true);
  }

  protected onPasswordChanged(): void {
    this.resetToken.set(null);
    this.tokenService.clearToken();
    this.loginNotice.set('Your password has been changed. Log in with the new one.');
    this.showLogin.set(true);
  }

  protected switchToRegister(): void {
    this.closeLogin();
    this.showRegister.set(true);
  }

  protected switchToLogin(): void {
    this.showRegister.set(false);
    this.showForgotPassword.set(false);
    this.showLogin.set(true);
  }

  protected onLoggedIn(): void {
    this.router.navigateByUrl('/dashboard');
  }

  protected logout(): void {
    this.tokenService.clearToken();
    this.closeMenu();
    this.router.navigateByUrl('/');
  }

  protected toggleMenu(): void {
    this.menuOpen.update((open) => !open);
  }

  protected closeMenu(): void {
    this.menuOpen.set(false);
  }

  // Removes the token from the address bar and the history.
  private openPasswordReset(token: string): void {
    this.showLogin.set(false);
    this.showRegister.set(false);
    this.showForgotPassword.set(false);
    this.resetToken.set(token);
    void this.router.navigateByUrl('/', { replaceUrl: true });
  }

  private toLabel(path: string): string {
    const text = path.replace(/[-/]+/g, ' ').trim();
    return text.charAt(0).toUpperCase() + text.slice(1);
  }
}

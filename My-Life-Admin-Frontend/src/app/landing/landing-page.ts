import { Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthTokenService } from '../auth/auth-token.service';
import { LoginModal } from '../login/login-modal';
import { ForgotPasswordModal } from '../password-reset/forgot-password-modal';
import { RegisterModal } from '../register/register-modal';

@Component({
  selector: 'app-landing-page',
  imports: [LoginModal, RegisterModal, ForgotPasswordModal, RouterLink],
  templateUrl: './landing-page.html',
})
export class LandingPage {
  protected readonly features = [
    {
      title: 'Dashboard',
      description: 'See your recent documents, upcoming events and reminders at a glance.',
      route: '/dashboard',
      icon: 'M9 12.75 11.25 15 15 9.75M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
    },
    {
      title: 'Documents',
      description: 'Upload and organize passports, receipts, insurance and other important papers.',
      route: '/documents',
      icon: 'M19.5 14.25v-2.625a3.375 3.375 0 0 0-3.375-3.375h-1.5A1.125 1.125 0 0 1 13.5 7.125v-1.5a3.375 3.375 0 0 0-3.375-3.375H8.25m0 12.75h7.5m-7.5 3H12M10.5 2.25H5.625c-.621 0-1.125.504-1.125 1.125v17.25c0 .621.504 1.125 1.125 1.125h12.75c.621 0 1.125-.504 1.125-1.125V11.25a9 9 0 0 0-9-9Z',
    },
    {
      title: 'Events',
      description:
        'Keep track of expiry dates, renewals and other important dates in your calendar.',
      route: '/events',
      icon: 'M14.857 17.082a23.848 23.848 0 0 0 5.454-1.31A8.967 8.967 0 0 1 18 9.75V9A6 6 0 0 0 6 9v.75a8.967 8.967 0 0 1-2.312 6.022c1.733.64 3.56 1.085 5.455 1.31m5.714 0a24.255 24.255 0 0 1-5.714 0m5.714 0a3 3 0 1 1-5.714 0',
    },
    {
      title: 'Settings',
      description: 'Choose how My Life Admin looks and how it keeps you updated.',
      route: '/settings',
      icon: 'M9.594 3.94c.09-.542.56-.94 1.11-.94h2.593c.55 0 1.02.398 1.11.94l.213 1.281c.063.374.313.686.645.87.074.04.147.083.22.127.324.196.72.257 1.075.124l1.217-.456a1.125 1.125 0 0 1 1.37.49l1.296 2.247a1.125 1.125 0 0 1-.26 1.431l-1.003.827c-.293.24-.438.613-.431.992a6.759 6.759 0 0 1 0 .255c-.007.378.138.75.43.99l1.005.828c.424.35.534.954.26 1.43l-1.298 2.247a1.125 1.125 0 0 1-1.369.491l-1.217-.456c-.355-.133-.75-.072-1.076.124a6.57 6.57 0 0 1-.22.128c-.331.183-.581.495-.644.869l-.213 1.28c-.09.543-.56.941-1.11.941h-2.594c-.55 0-1.02-.398-1.11-.94l-.213-1.281c-.062-.374-.312-.686-.644-.87a6.52 6.52 0 0 1-.22-.127c-.325-.196-.72-.257-1.076-.124l-1.217.456a1.125 1.125 0 0 1-1.369-.49l-1.297-2.247a1.125 1.125 0 0 1 .26-1.43l1.004-.827c.292-.24.437-.613.43-.992a6.932 6.932 0 0 1 0-.255c.007-.378-.138-.75-.43-.99l-1.004-.828a1.125 1.125 0 0 1-.26-1.43l1.297-2.247a1.125 1.125 0 0 1 1.37-.491l1.216.456c.356.133.751.072 1.076-.124.072-.044.146-.087.22-.128.332-.183.582-.495.644-.869l.214-1.28ZM15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0Z',
    },
  ];

  private readonly router = inject(Router);
  private readonly authTokenService = inject(AuthTokenService);

  protected readonly isLoggedIn = this.authTokenService.isLoggedIn;
  protected readonly showLogin = signal(false);
  protected readonly showRegister = signal(false);
  protected readonly showForgotPassword = signal(false);

  protected switchToRegister(): void {
    this.showLogin.set(false);
    this.showRegister.set(true);
  }

  protected switchToForgotPassword(): void {
    this.showLogin.set(false);
    this.showForgotPassword.set(true);
  }

  protected switchToLogin(): void {
    this.showRegister.set(false);
    this.showForgotPassword.set(false);
    this.showLogin.set(true);
  }

  protected onLoggedIn(): void {
    this.router.navigateByUrl('/dashboard');
  }
}

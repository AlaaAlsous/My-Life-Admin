import { Injectable, signal } from '@angular/core';

export type AuthDialog = 'login' | 'register' | 'forgot' | 'reset';

const defaultPage = '/dashboard';

@Injectable({ providedIn: 'root' })
export class AuthDialogs {
  private readonly currentSignal = signal<AuthDialog | null>(null);
  private readonly noticeSignal = signal<string | null>(null);
  private returnUrl = defaultPage;

  readonly current = this.currentSignal.asReadonly();
  readonly notice = this.noticeSignal.asReadonly();

  open(dialog: AuthDialog, notice: string | null = null): void {
    this.currentSignal.set(dialog);
    this.noticeSignal.set(notice);
  }

  /** Asks for a login and remembers the page the user wanted to see. */
  requireLogin(returnUrl: string, notice = 'Log in to continue.'): void {
    this.returnUrl = returnUrl;
    this.open('login', notice);
  }

  close(): void {
    this.currentSignal.set(null);
    this.noticeSignal.set(null);
    this.returnUrl = defaultPage;
  }

  /** Closes the dialog and returns the page to show after the login. */
  finishLogin(): string {
    const url = this.returnUrl;
    this.close();
    return url;
  }
}

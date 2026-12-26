import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthDialogs } from './auth-dialogs';
import { AuthTokenService } from './auth-token.service';

export const authGuard: CanActivateFn = (_, state) => {
  if (inject(AuthTokenService).getToken()) {
    return true;
  }

  inject(AuthDialogs).requireLogin(state.url);
  return inject(Router).createUrlTree(['/']);
};

export const guestGuard: CanActivateFn = (route) => {
  if (!inject(AuthTokenService).getToken()) {
    return true;
  }

  // The fragment may hold a password reset link.
  return inject(Router).createUrlTree(['/dashboard'], { fragment: route.fragment ?? undefined });
};

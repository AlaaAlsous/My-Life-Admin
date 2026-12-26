import { TestBed } from '@angular/core/testing';
import { Router, UrlTree, provideRouter } from '@angular/router';
import { AuthTokenService } from './auth-token.service';
import { AuthDialogs } from './auth-dialogs';
import { authGuard, guestGuard } from './auth.guard';

function makeToken(exp: number): string {
  const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const payload = btoa(JSON.stringify({ exp }));
  return `${header}.${payload}.signature`;
}

describe('authGuard', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  afterEach(() => localStorage.clear());

  const run = () =>
    TestBed.runInInjectionContext(() => authGuard({} as never, { url: '/documents/7' } as never));

  it('redirects to the landing page without a token', () => {
    const result = run();
    expect(result instanceof UrlTree).toBe(true);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/');
  });

  it('asks for a login and remembers the page', () => {
    run();
    const dialogs = TestBed.inject(AuthDialogs);

    expect(dialogs.current()).toBe('login');
    expect(dialogs.finishLogin()).toBe('/documents/7');
    expect(dialogs.current()).toBeNull();
    expect(dialogs.finishLogin()).toBe('/dashboard');
  });

  it('forgets the page when the login is closed', () => {
    run();
    const dialogs = TestBed.inject(AuthDialogs);
    dialogs.close();

    expect(dialogs.finishLogin()).toBe('/dashboard');
  });

  it('sends logged-in users from the landing page to their overview', () => {
    const guest = () =>
      TestBed.runInInjectionContext(() =>
        guestGuard({ fragment: 'reset=a' } as never, {} as never),
      );
    expect(guest()).toBe(true);

    TestBed.inject(AuthTokenService).setToken('jwt');
    expect(TestBed.inject(Router).serializeUrl(guest() as UrlTree)).toBe('/dashboard#reset=a');
  });

  it('allows navigation with a token', () => {
    TestBed.inject(AuthTokenService).setToken('jwt');
    expect(run()).toBe(true);
  });

  it('redirects to the landing page when the token has expired', () => {
    TestBed.inject(AuthTokenService).setToken(makeToken(Math.floor(Date.now() / 1000) - 3600));

    const result = run();

    expect(result instanceof UrlTree).toBe(true);
    expect(TestBed.inject(Router).serializeUrl(result as UrlTree)).toBe('/');
  });
});

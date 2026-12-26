import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, Routes, provideRouter } from '@angular/router';
import { AuthTokenService } from '../auth/auth-token.service';
import { AppLayout } from './app-layout';

@Component({ template: '<p>Tasks page</p>' })
class TasksPage {}

async function setup(routes: Routes = []) {
  await TestBed.configureTestingModule({
    imports: [AppLayout],
    providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter(routes)],
  }).compileComponents();

  const fixture = TestBed.createComponent(AppLayout);
  fixture.detectChanges();
  return { fixture, el: fixture.nativeElement as HTMLElement };
}

describe('AppLayout', () => {
  it('renders header, main with router outlet, and footer', async () => {
    const { el } = await setup();

    expect(el.querySelector('header')).toBeTruthy();
    expect(el.querySelector('main router-outlet')).toBeTruthy();
    expect(el.querySelector('footer')).toBeTruthy();
  });

  it('shows no navigation when no routes exist', async () => {
    const { el } = await setup();

    expect(el.querySelector('nav')).toBeNull();
  });

  it('shows navigation links only for existing routes', async () => {
    const { el } = await setup([
      { path: 'tasks', component: TasksPage },
      { path: '', redirectTo: 'tasks', pathMatch: 'full' },
      { path: '**', redirectTo: '' },
    ]);

    const links = Array.from(el.querySelectorAll('header nav a'));
    expect(links.length).toBe(1);
    expect(links[0].textContent).toContain('Tasks');
    expect(links[0].getAttribute('href')).toBe('/tasks');
    expect(el.querySelector('header nav')?.getAttribute('aria-label')).toBe('Main navigation');
  });

  it('shows a bottom menu with the same links and the chat when logged in', async () => {
    localStorage.setItem('my-life-admin.auth-token', 'jwt');
    const { fixture, el } = await setup([{ path: 'tasks', component: TasksPage }]);
    const menu = el.querySelector('nav.fixed')!;

    expect(menu.querySelector('a')?.getAttribute('href')).toBe('/tasks');

    const chat = menu.querySelector<HTMLButtonElement>('button')!;
    expect(chat.getAttribute('aria-expanded')).toBe('false');
    chat.click();
    fixture.detectChanges();

    expect(chat.getAttribute('aria-expanded')).toBe('true');
    expect(el.querySelector('app-chat-widget h2')?.textContent).toContain('AI assistant');
    localStorage.clear();
  });

  it('opens the dialog for a new password from a reset link and removes the token', async () => {
    const { fixture, el } = await setup([{ path: '', component: TasksPage }]);
    const router = TestBed.inject(Router);

    await router.navigateByUrl('/#reset=a.b.c');
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.querySelector('app-reset-password-modal')).toBeTruthy();
    expect(router.url).toBe('/');
  });

  it('shows app info in the footer', async () => {
    const { el } = await setup();
    const footer = el.querySelector('footer')!;

    expect(footer.textContent).toContain('My Life Admin');
    expect(footer.textContent).toContain(`${new Date().getFullYear()}`);
  });

  it('shows Log out and guarded links when logged in, and logs out', async () => {
    localStorage.clear();
    localStorage.setItem('my-life-admin.auth-token', 'jwt');
    const { fixture, el } = await setup([
      { path: 'tasks', component: TasksPage, canActivate: [() => true] },
    ]);

    expect(el.querySelector('header nav a')?.textContent).toContain('Tasks');
    const logout = Array.from(el.querySelectorAll<HTMLButtonElement>('header button')).find(
      (b) => b.textContent?.trim() === 'Log out',
    )!;
    expect(logout).toBeTruthy();

    logout.click();
    fixture.detectChanges();

    expect(TestBed.inject(AuthTokenService).getToken()).toBeNull();
    expect(el.querySelector('header nav')).toBeNull();
    localStorage.clear();
  });

  it('switches between the dialogs', async () => {
    const { fixture, el } = await setup();
    const click = (label: string) => {
      Array.from(el.querySelectorAll('button'))
        .find((button) => button.textContent?.trim() === label)!
        .click();
      fixture.detectChanges();
    };

    click('Log in');
    click('Forgot password?');
    expect(el.querySelector('app-login-modal')).toBeNull();
    expect(el.querySelector('app-forgot-password-modal')).not.toBeNull();

    click('Back to log in');
    click('Create one');
    expect(el.querySelectorAll('[role="dialog"]').length).toBe(1);
    expect(el.querySelector('app-register-modal')).not.toBeNull();
  });

  it('hides guarded links when logged out', async () => {
    localStorage.clear();
    const { el } = await setup([
      { path: 'tasks', component: TasksPage, canActivate: [() => true] },
    ]);

    expect(el.querySelector('header nav')).toBeNull();
  });

  it('opens and closes the login modal from the header button', async () => {
    const { fixture, el } = await setup();
    const loginButton = Array.from(el.querySelectorAll<HTMLButtonElement>('header button')).find(
      (b) => b.textContent?.trim() === 'Log in',
    )!;

    expect(el.querySelector('app-login-modal')).toBeNull();

    loginButton.click();
    fixture.detectChanges();
    expect(el.querySelector('[role="dialog"]')).toBeTruthy();

    el.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click();
    fixture.detectChanges();
    expect(el.querySelector('app-login-modal')).toBeNull();
  });
});

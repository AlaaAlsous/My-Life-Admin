import { TestBed } from '@angular/core/testing';
import { AuthDialogs } from '../auth/auth-dialogs';
import { LandingPage } from './landing-page';

describe('LandingPage', () => {
  function setup() {
    const fixture = TestBed.createComponent(LandingPage);
    fixture.detectChanges();
    return { el: fixture.nativeElement as HTMLElement, dialogs: TestBed.inject(AuthDialogs) };
  }

  it('opens registration and login from the top of the page', () => {
    const { el, dialogs } = setup();
    const hero = el.querySelector('section[aria-labelledby="hero-heading"]')!;
    const [start, login] = Array.from(hero.querySelectorAll('button'));

    expect(hero.querySelector('h1')?.textContent).toContain('organized in one place');
    start.click();
    expect(dialogs.current()).toBe('register');
    login.click();
    expect(dialogs.current()).toBe('login');
  });

  it('presents the features as plain text without links', () => {
    const { el } = setup();

    expect(el.querySelectorAll('h3').length).toBe(4);
    expect(el.querySelectorAll('a').length).toBe(0);
  });
});

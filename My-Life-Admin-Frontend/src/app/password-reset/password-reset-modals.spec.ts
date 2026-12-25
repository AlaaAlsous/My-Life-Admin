import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ForgotPasswordModal } from './forgot-password-modal';
import { ResetPasswordModal } from './reset-password-modal';

const forgotUrl = 'http://localhost:5076/api/auth/forgot-password';
const resetUrl = 'http://localhost:5076/api/auth/reset-password';

async function setup<T>(component: Type<T>, inputs: Record<string, unknown> = {}) {
  await TestBed.configureTestingModule({
    imports: [component],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  }).compileComponents();

  const fixture = TestBed.createComponent(component);
  for (const [name, value] of Object.entries(inputs)) {
    fixture.componentRef.setInput(name, value);
  }
  fixture.detectChanges();
  const el = fixture.nativeElement as HTMLElement;

  const fill = (selector: string, value: string) => {
    const field = el.querySelector<HTMLInputElement>(selector)!;
    field.value = value;
    field.dispatchEvent(new Event('input'));
  };
  const submit = () => {
    el.querySelector('form')!.dispatchEvent(new Event('submit'));
    fixture.detectChanges();
  };

  return { fixture, el, http: TestBed.inject(HttpTestingController), fill, submit };
}

describe('ForgotPasswordModal', () => {
  it('asks for a link and says the same whether or not the account exists', async () => {
    const { fixture, el, http, fill, submit } = await setup(ForgotPasswordModal);
    fill('#forgot-email', 'user@example.com');

    submit();
    const req = http.expectOne(forgotUrl);
    expect(req.request.body).toEqual({ email: 'user@example.com' });
    req.flush(null, { status: 202, statusText: 'Accepted' });
    fixture.detectChanges();

    expect(el.querySelector('form')).toBeNull();
    expect(el.textContent).toContain('If the account exists, a link is on its way.');
  });

  it('does not call the API without a valid email', async () => {
    const { el, http, fill, submit } = await setup(ForgotPasswordModal);
    fill('#forgot-email', 'not-an-email');

    submit();

    http.expectNone(forgotUrl);
    expect(el.textContent).toContain('Enter a valid email address.');
  });

  it('says when email is not set up', async () => {
    const { fixture, el, http, fill, submit } = await setup(ForgotPasswordModal);
    fill('#forgot-email', 'user@example.com');

    submit();
    http.expectOne(forgotUrl).flush({}, { status: 503, statusText: 'Service Unavailable' });
    fixture.detectChanges();

    expect(el.textContent).toContain('Password reset by email is not set up.');
  });
});

describe('ResetPasswordModal', () => {
  it('saves the new password with the token from the link', async () => {
    const { fixture, http, fill, submit } = await setup(ResetPasswordModal, { token: 'abc' });
    const changed = vi.fn();
    fixture.componentInstance.passwordChanged.subscribe(changed);
    fill('#reset-password', 'NewPassword2!');
    fill('#reset-repeat', 'NewPassword2!');

    submit();
    const req = http.expectOne(resetUrl);
    expect(req.request.body).toEqual({ token: 'abc', newPassword: 'NewPassword2!' });
    req.flush(null, { status: 204, statusText: 'No Content' });

    expect(changed).toHaveBeenCalled();
  });

  it('does not call the API for short or different passwords', async () => {
    const { el, http, fill, submit } = await setup(ResetPasswordModal, { token: 'abc' });

    fill('#reset-password', 'short');
    fill('#reset-repeat', 'short');
    submit();
    expect(el.textContent).toContain('Password must be at least 8 characters.');

    fill('#reset-password', 'NewPassword2!');
    fill('#reset-repeat', 'NewPassword3!');
    submit();
    expect(el.textContent).toContain('The passwords are not the same.');

    http.expectNone(resetUrl);
  });

  it('offers a new link when the link is no longer valid', async () => {
    const { fixture, el, http, fill, submit } = await setup(ResetPasswordModal, { token: 'old' });
    fill('#reset-password', 'NewPassword2!');
    fill('#reset-repeat', 'NewPassword2!');

    submit();
    http.expectOne(resetUrl).flush({}, { status: 400, statusText: 'Bad Request' });
    fixture.detectChanges();

    expect(el.textContent).toContain('The link is no longer valid. Ask for a new one.');
    expect(el.textContent).toContain('Send a new link');
  });
});

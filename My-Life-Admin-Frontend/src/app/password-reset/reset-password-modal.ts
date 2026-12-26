import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, input, output, signal } from '@angular/core';
import { Dialog } from '../shared/dialog/dialog';
import { ShowPassword } from '../auth/show-password';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { PasswordResetService } from './password-reset.service';

@Component({
  selector: 'app-reset-password-modal',
  imports: [Dialog, ReactiveFormsModule, ShowPassword],
  templateUrl: './reset-password-modal.html',
})
export class ResetPasswordModal {
  private readonly fb = inject(FormBuilder);
  private readonly passwordResetService = inject(PasswordResetService);

  readonly token = input.required<string>();

  readonly closed = output<void>();
  readonly passwordChanged = output<void>();
  readonly newLinkRequested = output<void>();

  protected readonly submitting = signal(false);
  protected readonly linkInvalid = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    password: ['', [Validators.required, Validators.minLength(8)]],
    repeat: [''],
  });

  protected get password() {
    return this.form.controls.password;
  }

  protected get repeat() {
    return this.form.controls.repeat;
  }

  protected passwordsMatch(): boolean {
    return this.password.value === this.repeat.value;
  }

  protected submit(): void {
    this.errorMessage.set(null);
    if (this.form.invalid || !this.passwordsMatch()) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.passwordResetService.reset(this.token(), this.password.value).subscribe({
      next: () => {
        this.submitting.set(false);
        this.passwordChanged.emit();
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.linkInvalid.set(err.status === 400);
        this.errorMessage.set(this.toMessage(err));
      },
    });
  }

  protected close(): void {
    this.closed.emit();
  }

  private toMessage(err: HttpErrorResponse): string {
    if (err.status === 400) {
      return 'The link is no longer valid. Ask for a new one.';
    }
    if (err.status === 429) {
      return 'Too many attempts. Wait a minute and try again.';
    }
    if (err.status === 0) {
      return 'Could not reach the server. Please try again later.';
    }
    return 'Something went wrong. Please try again.';
  }
}

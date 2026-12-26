import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, output, signal } from '@angular/core';
import { Dialog } from '../shared/dialog/dialog';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { PasswordResetService } from './password-reset.service';

@Component({
  selector: 'app-forgot-password-modal',
  imports: [Dialog, ReactiveFormsModule],
  templateUrl: './forgot-password-modal.html',
})
export class ForgotPasswordModal {
  private readonly fb = inject(FormBuilder);
  private readonly passwordResetService = inject(PasswordResetService);

  readonly closed = output<void>();
  readonly loginRequested = output<void>();

  protected readonly submitting = signal(false);
  protected readonly sent = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    email: ['', [Validators.required, Validators.email]],
  });

  protected get email() {
    return this.form.controls.email;
  }

  protected submit(): void {
    this.errorMessage.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    this.passwordResetService.requestLink(this.email.value).subscribe({
      next: () => {
        this.submitting.set(false);
        this.sent.set(true);
      },
      error: (err: HttpErrorResponse) => {
        this.submitting.set(false);
        this.errorMessage.set(this.toMessage(err));
      },
    });
  }

  protected close(): void {
    this.closed.emit();
  }

  private toMessage(err: HttpErrorResponse): string {
    if (err.status === 429) {
      return 'Too many attempts. Wait a minute and try again.';
    }
    if (err.status === 503) {
      return 'Password reset by email is not set up.';
    }
    if (err.status === 0) {
      return 'Could not reach the server. Please try again later.';
    }
    return 'Something went wrong. Please try again.';
  }
}

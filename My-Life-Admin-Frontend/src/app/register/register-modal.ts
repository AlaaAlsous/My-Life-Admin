import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Dialog } from '../shared/dialog/dialog';
import { ShowPassword } from '../auth/show-password';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RegisterService } from './register.service';

@Component({
  selector: 'app-register-modal',
  imports: [Dialog, ReactiveFormsModule, ShowPassword],
  templateUrl: './register-modal.html',
})
export class RegisterModal {
  private readonly fb = inject(FormBuilder);
  private readonly registerService = inject(RegisterService);

  readonly closed = output<void>();
  readonly loggedIn = output<void>();
  readonly loginRequested = output<void>();

  protected readonly submitting = signal(false);
  protected readonly codeRequired = signal(false);
  protected readonly registrationClosed = signal(false);
  protected readonly errorMessage = signal<string | null>(null);

  protected readonly form = this.fb.nonNullable.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, Validators.minLength(8)]],
    code: [''],
  });

  constructor() {
    this.registerService
      .getInfo()
      .pipe(takeUntilDestroyed())
      .subscribe({
        next: (info) => {
          this.registrationClosed.set(info.closed);
          this.showCodeField(info.codeRequired);
        },
        error: () => this.showCodeField(false),
      });
  }

  protected get name() {
    return this.form.controls.name;
  }

  protected get email() {
    return this.form.controls.email;
  }

  protected get password() {
    return this.form.controls.password;
  }

  protected get code() {
    return this.form.controls.code;
  }

  protected submit(): void {
    this.errorMessage.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.submitting.set(true);
    const { code, ...account } = this.form.getRawValue();
    const request = this.codeRequired() ? { ...account, code } : account;
    this.registerService.register(request).subscribe({
      next: () => {
        this.submitting.set(false);
        this.loggedIn.emit();
        this.closed.emit();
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

  private showCodeField(required: boolean): void {
    this.codeRequired.set(required);
    this.code.setValidators(required ? Validators.required : null);
    this.code.updateValueAndValidity();
  }

  private toMessage(err: HttpErrorResponse): string {
    if (err.status === 409) {
      return 'This email is already registered.';
    }
    if (err.status === 400 && typeof err.error?.error === 'string') {
      return err.error.error;
    }
    if (err.status === 429) {
      return 'Too many attempts. Wait a minute and try again.';
    }
    if (err.status === 0) {
      return 'Could not reach the server. Please try again later.';
    }
    return 'Something went wrong while registering. Please try again.';
  }
}

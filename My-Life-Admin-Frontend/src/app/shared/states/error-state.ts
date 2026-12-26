import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-error-state',
  template: `
    <div class="rounded-control bg-surface-error px-4 py-3 text-error" role="alert">
      <p class="text-label">{{ message() }}</p>
      @if (retryLabel(); as label) {
        <button type="button" class="btn btn-small btn-danger mt-3" (click)="retry.emit()">
          {{ label }}
        </button>
      }
    </div>
  `,
})
export class ErrorState {
  readonly message = input.required<string>();
  readonly retryLabel = input<string | null>(null);

  readonly retry = output<void>();
}

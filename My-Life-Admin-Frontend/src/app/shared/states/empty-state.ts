import { Component, input, output } from '@angular/core';

@Component({
  selector: 'app-empty-state',
  template: `
    <div class="px-4 py-8 text-center">
      <h2 class="text-title font-semibold">{{ title() }}</h2>
      <p class="mt-2 text-text-muted">{{ message() }}</p>
      @if (actionLabel(); as label) {
        <button type="button" class="btn btn-primary mt-4" (click)="action.emit()">
          {{ label }}
        </button>
      }
    </div>
  `,
})
export class EmptyState {
  readonly title = input.required<string>();
  readonly message = input.required<string>();
  readonly actionLabel = input<string | null>(null);

  readonly action = output<void>();
}

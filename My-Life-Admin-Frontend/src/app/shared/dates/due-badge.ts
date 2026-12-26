import { Component, computed, input } from '@angular/core';
import { daysUntil, dueLabel, SOON_DAYS } from './dates';

@Component({
  selector: 'app-due-badge',
  template: `
    <span
      class="inline-block rounded-full px-3 py-1 text-xs font-semibold whitespace-nowrap"
      [class]="tone()"
      >{{ label() }}</span
    >
  `,
})
export class DueBadge {
  readonly date = input.required<string>();

  protected readonly label = computed(() => dueLabel(this.date()));

  protected readonly tone = computed(() => {
    const days = daysUntil(this.date());

    if (days < 0) return 'bg-surface-error text-error';
    if (days <= SOON_DAYS) return 'bg-amber-100 text-amber-800';
    return 'bg-surface-muted text-text-muted ring-1 ring-border-soft';
  });
}

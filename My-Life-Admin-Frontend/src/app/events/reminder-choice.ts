import { Component, computed, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { CUSTOM_REMINDER, reminderOptionsFor } from './reminder-options';

@Component({
  selector: 'app-reminder-choice',
  imports: [FormsModule],
  template: `
    <label class="block text-label font-medium text-plum" [for]="inputId()">{{ label() }}</label>
    <select
      class="field"
      [id]="inputId()"
      [(ngModel)]="choice"
      [ngModelOptions]="{ standalone: true }"
    >
      <option [ngValue]="null">{{ emptyLabel() }}</option>
      @for (option of options(); track option.index) {
        <option [ngValue]="option.index">{{ option.label }}</option>
      }
    </select>

    @if (choice() === customReminder) {
      <label class="mt-3 block text-label font-medium text-plum" [for]="inputId() + '-custom'">
        Date and time
      </label>
      <input
        type="datetime-local"
        class="field"
        [id]="inputId() + '-custom'"
        [(ngModel)]="custom"
        [ngModelOptions]="{ standalone: true }"
      />
    }
  `,
})
export class ReminderChoice {
  readonly eventDate = input.required<string>();
  readonly inputId = input.required<string>();
  readonly label = input('When should we email you?');
  readonly emptyLabel = input('Choose a time');

  readonly choice = model<number | null>(null);
  readonly custom = model('');

  protected readonly customReminder = CUSTOM_REMINDER;
  protected readonly options = computed(() => reminderOptionsFor(this.eventDate()));
}

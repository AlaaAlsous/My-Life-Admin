import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, model, signal } from '@angular/core';
import { EventDto } from '../models/event.dto';
import { ReminderDto, ReminderStatus } from '../models/reminder.dto';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { daysUntil } from '../shared/dates/dates';
import { ErrorState } from '../shared/states/error-state';
import { ReminderChoice } from './reminder-choice';
import { reminderDate } from './reminder-options';
import { ReminderService } from './reminder.service';

@Component({
  selector: 'app-reminder-panel',
  imports: [DatePipe, ErrorState, ReminderChoice],
  templateUrl: './reminder-panel.html',
})
export class ReminderPanel {
  private readonly reminderService = inject(ReminderService);
  private readonly confirmation = inject(ConfirmationService);

  readonly event = input.required<EventDto>();
  readonly reminder = model<ReminderDto | undefined>();

  protected readonly ReminderStatus = ReminderStatus;
  protected readonly expired = computed(() => daysUntil(this.event().eventDate) < 0);

  protected readonly choice = signal<number | null>(null);
  protected readonly custom = signal('');
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly success = signal<string | null>(null);

  protected save(): void {
    const choice = this.choice();

    if (choice === null || this.saving()) {
      return;
    }

    const event = this.event();
    const current = this.reminder();
    const date = reminderDate(event.eventDate, choice, this.custom());

    this.clearMessages();

    if (!date) {
      this.error.set('Choose a date and time that has not passed.');
      return;
    }

    const details = {
      eventId: event.id,
      documentId: current?.documentId ?? null,
      reminderDate: date,
    };

    this.saving.set(true);

    (current
      ? this.reminderService.update(current.id, details)
      : this.reminderService.create(details)
    ).subscribe({
      next: (saved) => {
        this.saving.set(false);
        this.choice.set(null);
        this.custom.set('');
        this.reminder.set(saved);
        this.success.set(
          current ? 'Reminder updated successfully.' : 'Reminder created successfully.',
        );
      },
      error: () => {
        this.saving.set(false);
        this.error.set('Could not save the reminder. Please try again.');
      },
    });
  }

  protected remove(reminder: ReminderDto): void {
    void this.confirmation.confirm({
      title: 'Delete reminder?',
      description: 'You will not get an email about this date.',
      confirmLabel: 'Delete',
      cancelLabel: 'Cancel',
      destructive: true,
      onConfirm: () => {
        this.clearMessages();
        this.reminderService.delete(reminder.id).subscribe({
          next: () => {
            this.reminder.set(undefined);
            this.success.set('Reminder deleted successfully.');
          },
          error: () => this.error.set('Could not delete the reminder. Please try again.'),
        });
      },
    });
  }

  private clearMessages(): void {
    this.error.set(null);
    this.success.set(null);
  }
}

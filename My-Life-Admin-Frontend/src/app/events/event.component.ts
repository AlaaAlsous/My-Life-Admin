import { DatePipe, formatDate, NgTemplateOutlet } from '@angular/common';
import { Component, computed, inject, LOCALE_ID, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';
import { EventDto } from '../models/event.dto';
import { ReminderDto, ReminderStatus } from '../models/reminder.dto';
import { daysUntil } from '../shared/dates/dates';
import { DueBadge } from '../shared/dates/due-badge';
import { Dialog } from '../shared/dialog/dialog';
import { PageHeader } from '../shared/page-header/page-header';
import { DateTile } from '../shared/tiles/date-tile';
import { ErrorState } from '../shared/states/error-state';
import { LoadingState } from '../shared/states/loading-state';
import { buildMonthGrid, CalendarDay } from './calendar.utils';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { EventCalendar } from './event-calendar';
import { EventService } from './event.service';
import { ReminderPanel } from './reminder-panel';
import { ReminderService } from './reminder.service';

@Component({
  selector: 'app-event',
  standalone: true,
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    ErrorState,
    LoadingState,
    EventCalendar,
    Dialog,
    DateTile,
    DueBadge,
    NgTemplateOutlet,
    PageHeader,
    ReminderPanel,
  ],
  templateUrl: './event.component.html',
})
export class EventComponent implements OnInit, OnDestroy {
  private readonly eventService = inject(EventService);
  private readonly reminderService = inject(ReminderService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly route = inject(ActivatedRoute);
  private readonly locale = inject(LOCALE_ID);

  private eventsRequest?: Subscription;
  private allEventsRequest?: Subscription;
  private pendingEventId: number | null = null;

  protected readonly month = signal(this.startOfMonth(new Date()));
  protected readonly events = signal<EventDto[]>([]);
  protected readonly allEvents = signal<EventDto[]>([]);
  protected readonly reminders = signal<ReminderDto[]>([]);

  protected readonly isLoading = signal(false);
  protected readonly isLoadingAllEvents = signal(false);
  protected readonly errorMessage = signal('');
  protected readonly successMessage = signal('');

  protected readonly selectedDate = signal<Date | null>(null);
  protected readonly selectedEvents = signal<EventDto[] | null>(null);
  protected readonly view = signal<'list' | 'month'>('list');

  protected readonly editingEventId = signal<number | null>(null);
  protected readonly savingEvent = signal(false);

  protected editTitle = '';
  protected editDescription = '';
  protected editCategory = '';
  protected editDate = '';

  protected readonly sortedEvents = computed(() =>
    [...this.allEvents()].sort(
      (a, b) => new Date(a.eventDate).getTime() - new Date(b.eventDate).getTime(),
    ),
  );

  protected readonly upcomingEvents = computed(() =>
    this.sortedEvents().filter((event) => !this.isPastEvent(event)),
  );

  protected readonly pastEvents = computed(() =>
    this.sortedEvents()
      .filter((event) => this.isPastEvent(event))
      .reverse(),
  );

  protected readonly dialogHeading = computed(() => {
    const selected = this.selectedEvents() ?? [];
    return selected.length === 1
      ? this.displayTitle(selected[0])
      : `${selected.length} events on this day`;
  });

  protected readonly ReminderStatus = ReminderStatus;

  protected reminderSummary(event: EventDto): string {
    const reminder = this.getReminderForEvent(event.id);

    if (!reminder) return 'No reminder';

    switch (reminder.status) {
      case ReminderStatus.Sent:
        return 'Reminder sent';
      case ReminderStatus.Failed:
        return 'Reminder could not be sent';
      case ReminderStatus.Skipped:
        return 'Reminder not sent, emails are off';
      default:
        return reminder.nextAttemptAt
          ? 'Reminder not sent yet, trying again'
          : `Reminder on ${formatDate(reminder.reminderDate, 'mediumDate', this.locale)}`;
    }
  }

  protected displayTitle(event: EventDto): string {
    return event.title.replace(/\s+expires$/i, '').trim() || event.title;
  }

  protected isPastEvent(event: EventDto): boolean {
    return daysUntil(event.eventDate) < 0;
  }

  ngOnInit(): void {
    this.route.queryParamMap.subscribe((params) => {
      const raw = params.get('event');
      const id = raw ? Number(raw) : NaN;

      this.pendingEventId = Number.isFinite(id) ? id : null;

      if (this.pendingEventId != null) {
        this.tryResolvePendingEvent();
      }
    });

    this.loadEvents();
    this.loadAllEvents();
    this.loadReminders();
  }

  ngOnDestroy(): void {
    this.eventsRequest?.unsubscribe();
    this.allEventsRequest?.unsubscribe();
  }

  private tryResolvePendingEvent(): void {
    const id = this.pendingEventId;

    if (id == null) {
      return;
    }

    const event = this.allEvents().find((e) => e.id === id);

    if (!event) {
      return;
    }

    this.pendingEventId = null;
    this.onEventSelected(event);
  }

  protected reload(): void {
    this.loadEvents();
    this.loadAllEvents();
    this.loadReminders();
  }

  protected loadEvents(): void {
    this.isLoading.set(true);
    this.errorMessage.set('');
    this.eventsRequest?.unsubscribe();

    const grid = buildMonthGrid(this.month(), []);
    const from = grid[0].date;
    const lastDay = grid[grid.length - 1].date;

    const to = new Date(
      lastDay.getFullYear(),
      lastDay.getMonth(),
      lastDay.getDate(),
      23,
      59,
      59,
      999,
    );

    this.eventsRequest = this.eventService.getAll(from.toISOString(), to.toISOString()).subscribe({
      next: (events) => {
        this.events.set(events);
        this.isLoading.set(false);
      },
      error: () => {
        this.errorMessage.set('Could not load events.');
        this.isLoading.set(false);
      },
    });
  }

  protected loadAllEvents(): void {
    this.isLoadingAllEvents.set(true);
    this.allEventsRequest?.unsubscribe();

    this.allEventsRequest = this.eventService.getAll().subscribe({
      next: (events) => {
        this.allEvents.set(events);
        this.isLoadingAllEvents.set(false);

        if (this.pendingEventId != null) {
          this.tryResolvePendingEvent();
        }
      },
      error: () => {
        this.errorMessage.set('Could not load all events.');
        this.isLoadingAllEvents.set(false);
      },
    });
  }

  protected loadReminders(): void {
    this.reminderService.getAll().subscribe({
      next: (reminders) => this.reminders.set(reminders),
      error: () => this.errorMessage.set('Could not load reminders.'),
    });
  }

  protected onMonthChange(month: Date): void {
    this.month.set(this.startOfMonth(month));
    this.clearSelection();
    this.loadEvents();
  }

  protected onEventSelected(event: EventDto): void {
    this.cancelEditing();

    const eventDate = new Date(event.eventDate);
    const eventMonth = this.startOfMonth(eventDate);

    if (this.month().getTime() !== eventMonth.getTime()) {
      this.month.set(eventMonth);
      this.loadEvents();
    }

    this.clearMessages();
    this.selectedDate.set(eventDate);
    this.selectedEvents.set([event]);
  }

  protected onDaySelected(day: CalendarDay): void {
    if (day.events.length === 0) {
      return;
    }

    this.cancelEditing();
    this.clearMessages();
    this.selectedDate.set(day.date);
    this.selectedEvents.set(day.events);
  }

  protected closeDetails(): void {
    this.clearSelection();
    this.clearMessages();
  }

  private clearMessages(): void {
    this.errorMessage.set('');
    this.successMessage.set('');
  }

  protected clearSelection(): void {
    this.cancelEditing();
    this.selectedDate.set(null);
    this.selectedEvents.set(null);
  }

  protected startEditing(event: EventDto): void {
    this.editingEventId.set(event.id);

    this.editTitle = event.title;
    this.editDescription = event.description ?? '';
    this.editCategory = event.category;

    const date = new Date(event.eventDate);
    const localDate = new Date(date.getTime() - date.getTimezoneOffset() * 60000);

    this.editDate = localDate.toISOString().slice(0, 16);
  }

  protected cancelEditing(): void {
    this.editingEventId.set(null);
  }

  protected saveEvent(): void {
    const id = this.editingEventId();

    if (id === null || this.savingEvent() || !this.editTitle.trim() || !this.editDate) {
      return;
    }

    const originalEvent = this.allEvents().find((event) => event.id === id);

    if (!originalEvent) {
      this.errorMessage.set('Could not find event.');
      return;
    }

    this.savingEvent.set(true);
    this.errorMessage.set('');
    this.successMessage.set('');

    this.eventService
      .update(id, {
        documentId: originalEvent.documentId,
        title: this.editTitle.trim(),
        description: this.editDescription.trim() || null,
        category: this.editCategory.trim(),
        eventDate: new Date(this.editDate).toISOString(),
      })
      .subscribe({
        next: (updatedEvent) => {
          this.allEvents.update((events) =>
            events.map((event) => (event.id === id ? updatedEvent : event)),
          );

          this.loadEvents();

          this.selectedEvents.update(
            (events) => events?.map((event) => (event.id === id ? updatedEvent : event)) ?? null,
          );

          this.savingEvent.set(false);
          this.editingEventId.set(null);
          this.successMessage.set('Event updated successfully.');
        },
        error: () => {
          this.savingEvent.set(false);
          this.errorMessage.set('Could not update event.');
        },
      });
  }

  protected deleteEvent(event: EventDto): void {
    void this.confirmation.confirm({
      title: 'Delete event?',
      description: `Are you sure you want to delete "${event.title}"? This cannot be undone.`,
      confirmLabel: 'Delete',
      cancelLabel: 'Cancel',
      destructive: true,
      onConfirm: () => this.performDeleteEvent(event.id),
    });
  }

  private performDeleteEvent(eventId: number): void {
    this.errorMessage.set('');
    this.successMessage.set('');

    this.eventService.delete(eventId).subscribe({
      next: () => {
        this.events.update((events) => events.filter((event) => event.id !== eventId));

        this.allEvents.update((events) => events.filter((event) => event.id !== eventId));

        this.selectedEvents.update(
          (events) => events?.filter((event) => event.id !== eventId) ?? null,
        );

        this.reminders.update((reminders) =>
          reminders.filter((reminder) => reminder.eventId !== eventId),
        );

        this.editingEventId.set(null);
        if (this.selectedEvents()?.length === 0) {
          this.clearSelection();
        }
        this.successMessage.set('Event deleted successfully.');
      },
      error: () => {
        this.errorMessage.set('Could not delete event.');
      },
    });
  }

  protected getReminderForEvent(eventId: number): ReminderDto | undefined {
    return this.reminders().find((reminder) => reminder.eventId === eventId);
  }

  protected onReminderChange(eventId: number, reminder: ReminderDto | undefined): void {
    this.reminders.update((reminders) => [
      ...reminders.filter((existing) => existing.eventId !== eventId),
      ...(reminder ? [reminder] : []),
    ]);
  }

  private startOfMonth(date: Date): Date {
    return new Date(date.getFullYear(), date.getMonth(), 1);
  }
}

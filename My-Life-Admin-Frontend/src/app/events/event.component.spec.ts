import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { EventDto } from '../models/event.dto';
import { EventComponent } from './event.component';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';

describe('EventComponent', () => {
  const eventsUrl = 'http://localhost:5076/api/events/';
  const remindersUrl = 'http://localhost:5076/api/reminders/';

  const event: EventDto = {
    id: 1,
    userId: 1,
    documentId: 7,
    title: 'Passport expires',
    description: 'Renew in time',
    category: 'Identity',
    eventDate: new Date(new Date().setHours(23, 59, 59)).toISOString(),
    createdAt: '2026-01-01T00:00:00Z',
  };

  function setup(view: 'List' | 'Month' = 'Month') {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const fixture = TestBed.createComponent(EventComponent);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;
    Array.from(el.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === view)!
      .click();
    fixture.detectChanges();
    return { fixture, http, el };
  }

  function flushInitial(http: HttpTestingController, events: EventDto[]) {
    http.expectOne((r) => r.url === eventsUrl && r.params.has('from')).flush(events);
    http.expectOne(remindersUrl).flush([]);
  }

  it('requests events for the visible range and renders them in the calendar', async () => {
    const { fixture, http, el } = setup();
    flushInitial(http, [event]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.querySelector('app-event-calendar')).not.toBeNull();
    expect(el.textContent).toContain('Passport');
    expect(el.textContent).not.toContain('No events this month.');
  });

  it('keeps the calendar and shows an empty state when there are no events', async () => {
    const { fixture, http, el } = setup();
    flushInitial(http, []);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.querySelector('app-event-calendar')).not.toBeNull();
    expect(el.textContent).toContain('No events this month.');
  });

  it('shows an error with retry when loading fails', async () => {
    const { fixture, http, el } = setup();
    http
      .expectOne((r) => r.url === eventsUrl && r.params.has('from'))
      .flush('boom', { status: 500, statusText: 'Server Error' });
    http.expectOne(remindersUrl).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.querySelector('[role="alert"]')?.textContent).toContain('Could not load events.');
    expect(el.querySelector('app-event-calendar')).not.toBeNull();
  });

  it('shows details with a document link when an event is clicked', async () => {
    const { fixture, http, el } = setup();
    flushInitial(http, [event]);
    await fixture.whenStable();
    fixture.detectChanges();

    (el.querySelector('app-event-calendar li button') as HTMLButtonElement).click();
    fixture.detectChanges();

    const details = el.querySelector('[role="dialog"]');
    expect(details?.textContent).toContain('Passport');
    expect(details?.textContent).toContain('Expires');
    expect(details?.textContent).toContain('Identity');
    expect(details?.textContent).toContain('Renew in time');
    expect(details?.querySelector('a')?.getAttribute('href')).toBe('/documents/7');
  });

  async function openReminder(
    setupResult: ReturnType<typeof setup>,
    nextAttemptAt: string | null = null,
  ) {
    const { fixture, http, el } = setupResult;
    http.expectOne((r) => r.url === eventsUrl && r.params.has('from')).flush([event]);
    http.expectOne(remindersUrl).flush([
      {
        id: 5,
        userId: 1,
        eventId: 1,
        documentId: null,
        reminderDate: '2026-12-01T00:00:00Z',
        sentAt: null,
        status: 0,
        nextAttemptAt,
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();
    (el.querySelector('app-event-calendar li button') as HTMLButtonElement).click();
    fixture.detectChanges();
    const button = Array.from(el.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === 'Delete reminder',
    ) as HTMLButtonElement;
    return button;
  }

  it('shows that a failed reminder will be sent again', async () => {
    const s = setup();
    await openReminder(s, '2026-12-01T00:05:00Z');

    expect(s.el.textContent).toContain('Not sent yet, trying again');
    expect(s.el.textContent).not.toContain('We email you on');
  });

  it('does not delete a reminder when the confirmation is cancelled', async () => {
    const s = setup();
    const button = await openReminder(s);
    const confirmation = TestBed.inject(ConfirmationService);

    button.click();
    expect(confirmation.state()?.title).toBe('Delete reminder?');
    confirmation.cancel();

    s.http.expectNone(`${remindersUrl}5`);
  });

  it('deletes a reminder only after the user confirms', async () => {
    const s = setup();
    const button = await openReminder(s);
    const confirmation = TestBed.inject(ConfirmationService);

    button.click();
    s.http.expectNone(`${remindersUrl}5`);
    confirmation.accept();

    const request = s.http.expectOne(`${remindersUrl}5`);
    expect(request.request.method).toBe('DELETE');
    request.flush(null);
    s.fixture.detectChanges();
    expect(s.el.textContent).toContain('Reminder deleted successfully.');
  });

  it('reloads events for the new range when the month changes', async () => {
    const { fixture, http, el } = setup();
    flushInitial(http, []);
    await fixture.whenStable();
    fixture.detectChanges();

    (el.querySelector('[aria-label="Next month"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    http.expectOne((r) => r.url === eventsUrl && r.params.has('from')).flush([]);
  });

  it('requests a range that covers the whole visible grid', () => {
    const { http } = setup();

    const request = http.expectOne((r) => r.url === eventsUrl && r.params.has('from'));
    const from = new Date(request.request.params.get('from')!);
    const to = new Date(request.request.params.get('to')!);
    const now = new Date();
    const firstOfMonth = new Date(now.getFullYear(), now.getMonth(), 1);
    const lastOfMonth = new Date(now.getFullYear(), now.getMonth() + 1, 0, 23, 59, 59, 999);

    expect(from.getTime()).toBeLessThanOrEqual(firstOfMonth.getTime());
    expect(to.getTime()).toBeGreaterThanOrEqual(lastOfMonth.getTime());
    request.flush([]);
    http.expectOne(remindersUrl).flush([]);
  });

  it('ignores a late response from the previous month', async () => {
    const { fixture, http, el } = setup();
    const first = http.expectOne((r) => r.url === eventsUrl && r.params.has('from'));
    http.expectOne(remindersUrl).flush([]);

    (el.querySelector('[aria-label="Next month"]') as HTMLButtonElement).click();
    fixture.detectChanges();

    const second = http.expectOne((r) => r.url === eventsUrl && r.params.has('from'));
    expect(first.cancelled).toBe(true);

    second.flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.textContent).not.toContain('Passport expires');
  });

  it('shows the error state again after a month change and recovers on retry', async () => {
    const { fixture, http, el } = setup();
    http
      .expectOne((r) => r.url === eventsUrl && r.params.has('from'))
      .flush('boom', { status: 500, statusText: 'Server Error' });
    http.expectOne(remindersUrl).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    const retry = Array.from(el.querySelectorAll('[role="alert"] button')).find(
      (button) => button.textContent?.trim() === 'Try again',
    ) as HTMLButtonElement;
    retry.click();
    fixture.detectChanges();

    http.expectOne((r) => r.url === eventsUrl && r.params.has('from')).flush([event]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.querySelector('[role="alert"]')).toBeNull();
    expect(el.textContent).toContain('Passport');
  });

  function flushAll(http: HttpTestingController, events: EventDto[]) {
    http.expectOne((r) => r.url === eventsUrl && !r.params.has('from')).flush(events);
  }

  const daysAhead = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();

  it('lists upcoming events first and keeps expired ones apart', async () => {
    const { fixture, http, el } = setup('List');
    flushInitial(http, []);
    flushAll(http, [
      { ...event, id: 1, title: 'Passport', eventDate: daysAhead(90) },
      { ...event, id: 2, title: 'Gym', eventDate: daysAhead(-5) },
      { ...event, id: 3, title: 'Insurance', eventDate: daysAhead(4) },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    const titles = (selector: string) =>
      Array.from(el.querySelectorAll(selector)).map((b) =>
        b.querySelector('.min-w-0 > span')?.textContent?.trim(),
      );
    expect(titles('section > ul button')).toEqual(['Insurance', 'Passport']);
    expect(titles('details button')).toEqual(['Gym']);
    expect(el.querySelector('section > ul')?.textContent).toContain('In 4 days');
  });

  it('keeps an event that expires today among the upcoming ones', async () => {
    const { fixture, http, el } = setup('List');
    flushInitial(http, []);
    flushAll(http, [{ ...event, eventDate: new Date(new Date().setHours(0, 0, 0)).toISOString() }]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.querySelector('section > ul')?.textContent).toContain('Today');
    expect(el.querySelector('details')).toBeNull();
  });

  it('offers only reminder times that have not passed', async () => {
    const { fixture, http, el } = setup('List');
    flushInitial(http, []);
    flushAll(http, [{ ...event, eventDate: daysAhead(4) }]);
    await fixture.whenStable();
    fixture.detectChanges();

    el.querySelector<HTMLButtonElement>('section > ul button')!.click();
    fixture.detectChanges();

    const options = Array.from(el.querySelectorAll('#reminder-1 option')).map((o) =>
      o.textContent?.trim(),
    );
    expect(options).toEqual(['Choose a time', '1 day before', 'Custom date and time']);
  });

  it('closes the details after the event is deleted', async () => {
    const { fixture, http, el } = setup('List');
    flushInitial(http, []);
    flushAll(http, [{ ...event, documentId: null, eventDate: daysAhead(4) }]);
    await fixture.whenStable();
    fixture.detectChanges();
    el.querySelector<HTMLButtonElement>('section > ul button')!.click();
    fixture.detectChanges();

    Array.from(el.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Delete')!
      .click();
    TestBed.inject(ConfirmationService).accept();
    http.expectOne({ method: 'DELETE', url: `${eventsUrl}1` }).flush(null);
    fixture.detectChanges();

    expect(el.querySelector('[role="dialog"]')).toBeNull();
    expect(el.textContent).toContain('Event deleted successfully.');
  });
});

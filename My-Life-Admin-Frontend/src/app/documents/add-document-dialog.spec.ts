import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { AddDocumentDialog } from './add-document-dialog';

describe('AddDocumentDialog', () => {
  const url = 'http://localhost:5076/api/documents/';
  const eventsUrl = 'http://localhost:5076/api/events/';
  const remindersUrl = 'http://localhost:5076/api/reminders/';
  const uploaded = {
    id: 1,
    title: 'policy',
    fileName: 'policy.pdf',
    description: null,
    category: null,
    expiryDate: null,
    uploadedAt: '2026-06-01T00:00:00Z',
  };

  function setup() {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(AddDocumentDialog);
    const http = TestBed.inject(HttpTestingController);
    const closed = vi.fn();
    const saved = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);
    fixture.componentInstance.saved.subscribe(saved);
    fixture.detectChanges();
    const el = fixture.nativeElement as HTMLElement;

    const choose = (file: File) => {
      const input = el.querySelector<HTMLInputElement>('#doc-file')!;
      Object.defineProperty(input, 'files', { configurable: true, value: [file] });
      input.dispatchEvent(new Event('change'));
      fixture.detectChanges();
    };
    const fill = (id: string, value: string) => {
      const field = el.querySelector<HTMLInputElement>(id)!;
      field.value = value;
      field.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    };
    const value = (id: string) => el.querySelector<HTMLInputElement>(id)!.value;
    const save = () => {
      el.querySelector('form')!.dispatchEvent(new Event('submit'));
      fixture.detectChanges();
    };
    const upload = () => {
      choose(new File(['x'], 'policy.pdf', { type: 'application/pdf' }));
      http.expectOne(url).flush(uploaded);
      fixture.detectChanges();
    };

    return { fixture, http, el, closed, saved, choose, fill, value, save, upload };
  }

  it('uploads the chosen file, fills in what was read and saves it', () => {
    const s = setup();
    s.upload();
    s.http.expectOne(`${url}1/analyze`).flush({
      title: 'Home insurance',
      category: 'Insurance',
      description: null,
      expiryDate: '2030-01-13T12:00:00Z',
    });
    s.fixture.detectChanges();

    expect(s.value('#doc-title')).toBe('Home insurance');
    expect(s.value('#doc-category')).toBe('Insurance');
    expect(s.value('#doc-expiry')).toBe('2030-01-13');

    s.save();
    const request = s.http.expectOne(`${url}1`);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({
      title: 'Home insurance',
      category: 'Insurance',
      description: null,
      expiryDate: '2030-01-13T12:00:00.000Z',
    });
    request.flush(uploaded);

    s.http.expectOne(eventsUrl).flush([
      { id: 8, documentId: 2 },
      { id: 9, documentId: 1 },
    ]);
    const reminder = s.http.expectOne(remindersUrl);
    expect(reminder.request.body).toEqual({
      eventId: 9,
      documentId: null,
      reminderDate: '2030-01-06T12:00:00.000Z',
    });
    reminder.flush({ reminderDate: '2030-01-06T12:00:00Z' });
    expect(s.saved).toHaveBeenCalledWith({
      document: uploaded,
      reminder: { date: '2030-01-06T12:00:00Z' },
    });
  });

  function pickReminder(s: ReturnType<typeof setup>, label: string) {
    const select = s.el.querySelector<HTMLSelectElement>('#doc-reminder')!;
    select.selectedIndex = Array.from(select.options).findIndex((o) => o.text.trim() === label);
    select.dispatchEvent(new Event('change'));
    s.fixture.detectChanges();
  }

  it('adds no reminder when the user turns it off or the date has passed', () => {
    const s = setup();
    s.upload();
    expect(s.el.querySelector('#doc-reminder')).toBeNull();

    s.fill('#doc-expiry', '2030-01-13');
    pickReminder(s, 'No reminder');
    s.save();
    s.http.expectOne(`${url}1`).flush(uploaded);

    s.http.expectNone(remindersUrl);
    expect(s.saved).toHaveBeenCalledWith({ document: uploaded, reminder: 'none' });
  });

  it('keeps the document when the reminder could not be added', () => {
    const s = setup();
    s.upload();
    s.fill('#doc-expiry', '2030-01-13');
    s.save();
    s.http.expectOne(`${url}1`).flush(uploaded);
    s.http.expectOne(eventsUrl).flush(null, { status: 500, statusText: 'Error' });

    expect(s.saved).toHaveBeenCalledWith({ document: uploaded, reminder: 'failed' });
  });

  it('asks for a time before saving when a custom reminder is empty', () => {
    const s = setup();
    s.upload();
    s.fill('#doc-expiry', '2030-01-13');
    pickReminder(s, 'Custom date and time');
    s.save();

    s.http.expectNone(`${url}1`);
    expect(s.el.textContent).toContain('Choose a reminder date and time that has not passed.');
  });

  it('keeps what the user typed while the file was read', () => {
    const s = setup();
    s.upload();
    s.fill('#doc-title', 'My own title');
    s.http.expectOne(`${url}1/analyze`).flush({
      title: 'Read title',
      category: 'Insurance',
      description: null,
      expiryDate: null,
    });
    s.fixture.detectChanges();

    expect(s.value('#doc-title')).toBe('My own title');
    expect(s.value('#doc-category')).toBe('Insurance');
  });

  it('saves before the reading is done and requires a title', () => {
    const s = setup();
    s.upload();
    const analysis = s.http.expectOne(`${url}1/analyze`);

    s.fill('#doc-title', ' ');
    s.save();
    expect(s.el.textContent).toContain('A title is required.');

    s.fill('#doc-title', 'Passport');
    s.save();
    expect(analysis.cancelled).toBe(true);
    s.http.expectOne(`${url}1`).flush(uploaded);
    expect(s.saved).toHaveBeenCalled();
  });

  it('does not read the file when the page was left during the upload', () => {
    const s = setup();
    s.choose(new File(['x'], 'policy.pdf'));
    const request = s.http.expectOne(url);
    s.fixture.destroy();

    expect(() => request.flush(uploaded)).not.toThrow();
    s.http.expectNone(`${url}1/analyze`);
  });

  it('asks before an uploaded document is discarded', () => {
    const s = setup();
    s.upload();
    s.http.expectOne(`${url}1/analyze`).flush(null, { status: 500, statusText: 'Error' });
    s.fixture.detectChanges();
    expect(s.el.textContent).toContain('We could not read the file automatically.');

    const confirmation = TestBed.inject(ConfirmationService);
    s.el.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click();
    expect(s.closed).not.toHaveBeenCalled();
    expect(confirmation.state()?.title).toBe('Discard document?');

    confirmation.accept();
    s.http.expectOne({ method: 'DELETE', url: `${url}1` }).flush(null);
    expect(s.closed).toHaveBeenCalled();
  });

  it('tells why the AI did not help when a limit is reached', () => {
    const s = setup();
    s.upload();
    s.http.expectOne(`${url}1/analyze`).flush({
      title: 'First line',
      category: null,
      description: null,
      expiryDate: null,
      notice: 'You have used your 10 AI requests for today.',
    });
    s.fixture.detectChanges();

    expect(s.el.textContent).toContain('You have used your 10 AI requests for today.');
    expect(s.el.textContent).toContain('We filled in what we could without AI.');
    expect(s.value('#doc-title')).toBe('First line');
  });

  function readAgainButton(s: ReturnType<typeof setup>) {
    return Array.from(s.el.querySelectorAll('button')).find(
      (button) => button.textContent?.trim() === 'Read the file again',
    );
  }

  it('reads the file again and replaces only what the user has not changed', () => {
    const s = setup();
    s.upload();
    expect(readAgainButton(s)).toBeUndefined();
    s.http.expectOne(`${url}1/analyze`).flush({
      title: 'First line',
      category: null,
      description: 'Raw text',
      expiryDate: '2030-01-13T12:00:00Z',
      notice: 'Wait a minute and try again.',
    });
    s.fixture.detectChanges();
    s.fill('#doc-description', 'My own text');

    readAgainButton(s)!.click();
    s.fixture.detectChanges();
    expect(s.el.textContent).toContain('Reading your document…');
    readAgainButton(s)!.click();
    s.http.expectOne(`${url}1/analyze`).flush({
      title: 'Home insurance',
      category: 'Insurance',
      description: 'A summary',
      expiryDate: '2031-02-14T12:00:00Z',
    });
    s.fixture.detectChanges();

    expect(s.value('#doc-title')).toBe('Home insurance');
    expect(s.value('#doc-category')).toBe('Insurance');
    expect(s.value('#doc-description')).toBe('My own text');
    expect(s.value('#doc-expiry')).toBe('2031-02-14');
    expect(readAgainButton(s)).toBeUndefined();
    expect(s.el.textContent).not.toContain('Wait a minute');
  });

  it('removes a guessed date when the AI finds none', () => {
    const s = setup();
    s.upload();
    s.http.expectOne(`${url}1/analyze`).flush({
      title: 'Invoice 2030-01-13',
      category: null,
      description: 'Raw text',
      expiryDate: '2030-01-13T12:00:00Z',
      notice: 'Try again.',
    });
    s.fixture.detectChanges();
    expect(s.value('#doc-expiry')).toBe('2030-01-13');

    readAgainButton(s)!.click();
    s.http
      .expectOne(`${url}1/analyze`)
      .flush({ title: null, category: 'Receipt', description: null, expiryDate: null });
    s.fixture.detectChanges();

    expect(s.value('#doc-expiry')).toBe('');
    expect(s.value('#doc-title')).toBe('policy');
    expect(s.value('#doc-description')).toBe('');
    expect(s.el.querySelector('#doc-reminder')).toBeNull();
  });

  it('keeps the guesses and asks to check them when reading again fails', () => {
    const s = setup();
    s.upload();
    const guess = { title: 'First line', category: null, description: null, expiryDate: null };
    s.http.expectOne(`${url}1/analyze`).flush({ ...guess, notice: 'Try again.' });
    s.fixture.detectChanges();

    readAgainButton(s)!.click();
    s.http.expectOne(`${url}1/analyze`).flush(null, { status: 502, statusText: 'Error' });
    s.fixture.detectChanges();

    expect(s.value('#doc-title')).toBe('First line');
    expect(s.el.textContent).toContain('Check the details before you save.');
    expect(readAgainButton(s)).toBeTruthy();
  });

  it('can read the file again when discarding failed during the reading', () => {
    const s = setup();
    s.upload();
    const first = s.http.expectOne(`${url}1/analyze`);
    s.el.querySelector<HTMLButtonElement>('button[aria-label="Close"]')!.click();
    TestBed.inject(ConfirmationService).accept();
    expect(first.cancelled).toBe(true);
    s.http
      .expectOne({ method: 'DELETE', url: `${url}1` })
      .flush(null, { status: 500, statusText: 'Error' });
    s.fixture.detectChanges();

    expect(s.el.textContent).not.toContain('Reading your document…');
    readAgainButton(s)!.click();
    s.http.expectOne(`${url}1/analyze`);
  });

  it('does not bring back a suggestion that the user cleared', () => {
    const s = setup();
    s.upload();
    const result = { title: null, category: null, description: 'Raw text', expiryDate: null };
    s.http.expectOne(`${url}1/analyze`).flush({ ...result, notice: 'Try again.' });
    s.fixture.detectChanges();
    s.fill('#doc-description', '');

    readAgainButton(s)!.click();
    s.http.expectOne(`${url}1/analyze`).flush(result);
    s.fixture.detectChanges();

    expect(s.value('#doc-description')).toBe('');
  });

  it('can read the file again after a failure, but not when it had no text', () => {
    const s = setup();
    s.upload();
    s.http.expectOne(`${url}1/analyze`).flush(null, { status: 502, statusText: 'Error' });
    s.fixture.detectChanges();
    expect(s.el.textContent).toContain('We could not read the file automatically.');

    readAgainButton(s)!.click();
    s.http
      .expectOne(`${url}1/analyze`)
      .flush({ title: null, category: null, description: null, expiryDate: null });
    s.fixture.detectChanges();

    expect(s.el.textContent).toContain('We could not read the file automatically.');
    expect(readAgainButton(s)).toBeUndefined();
  });

  it('shows why the upload was refused when the storage is full', () => {
    const s = setup();
    s.choose(new File(['x'], 'policy.pdf'));
    s.http
      .expectOne(url)
      .flush(
        { error: 'You can store 50 MB in total.' },
        { status: 413, statusText: 'Payload Too Large' },
      );
    s.fixture.detectChanges();

    expect(s.el.textContent).toContain('You can store 50 MB in total.');
    expect(s.el.querySelector('#doc-file')).toBeTruthy();
  });

  it('refuses a file that is too large and allows another try after a failed upload', () => {
    const s = setup();
    const large = new File(['x'], 'large.pdf');
    Object.defineProperty(large, 'size', { value: 11 * 1024 * 1024 });
    s.choose(large);
    s.http.expectNone(url);
    expect(s.el.textContent).toContain('larger than 10 MB');

    s.choose(new File(['x'], 'policy.pdf'));
    s.http.expectOne(url).flush(null, { status: 400, statusText: 'Bad Request' });
    s.fixture.detectChanges();
    expect(s.el.textContent).toContain('Upload failed.');
    expect(s.el.querySelector('#doc-file')).toBeTruthy();
  });
});

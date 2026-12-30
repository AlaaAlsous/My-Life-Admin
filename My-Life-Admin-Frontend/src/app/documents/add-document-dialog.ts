import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, map, Observable, of, Subscription, switchMap } from 'rxjs';
import { EventService } from '../events/event.service';
import { ReminderChoice } from '../events/reminder-choice';
import { reminderDate, reminderOptionsFor, suggestedReminder } from '../events/reminder-options';
import { ReminderService } from '../events/reminder.service';
import { DocumentAnalysisDto, DocumentDto } from '../models/document.dto';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { fromDateInput, toDateInput } from '../shared/dates/dates';
import { Dialog } from '../shared/dialog/dialog';
import { ErrorState } from '../shared/states/error-state';
import { DocumentService } from './document.service';

export interface SavedDocument {
  document: DocumentDto;
  reminder: 'none' | 'failed' | { date: string };
}

const MAX_FILE_BYTES = 10 * 1024 * 1024;

@Component({
  selector: 'app-add-document-dialog',
  imports: [Dialog, ErrorState, ReminderChoice],
  templateUrl: './add-document-dialog.html',
})
export class AddDocumentDialog {
  private readonly documentService = inject(DocumentService);
  private readonly eventService = inject(EventService);
  private readonly reminderService = inject(ReminderService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly destroyRef = inject(DestroyRef);

  readonly categories = input<string[]>([]);

  readonly closed = output<void>();
  readonly saved = output<SavedDocument>();

  protected readonly fileName = signal('');
  protected readonly dragging = signal(false);
  protected readonly uploading = signal(false);
  protected readonly uploaded = signal<DocumentDto | null>(null);
  protected readonly analyzing = signal(false);
  protected readonly filledIn = signal(false);
  protected readonly notice = signal<string | null>(null);
  protected readonly canReadAgain = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected readonly title = signal('');
  protected readonly category = signal('');
  protected readonly description = signal('');
  protected readonly expiry = signal('');

  protected readonly pickedReminder = signal<number | null | undefined>(undefined);
  protected readonly customReminder = signal('');

  protected readonly expiryDate = computed(() =>
    fromDateInput(this.expiry(), this.analyzedExpiry()),
  );

  protected readonly reminderChoice = computed(() => {
    const expiryDate = this.expiryDate();
    const picked = this.pickedReminder();

    if (!expiryDate || picked === null) return null;

    return picked !== undefined &&
      reminderOptionsFor(expiryDate).some((option) => option.index === picked)
      ? picked
      : suggestedReminder(expiryDate);
  });

  private analysis?: Subscription;
  private suggested = { title: '', category: '', description: '', expiry: '' };
  private readonly analyzedExpiry = signal<string | null>(null);

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.upload(input.files?.[0]);
  }

  protected onDrop(event: DragEvent): void {
    event.preventDefault();
    this.dragging.set(false);
    this.upload(event.dataTransfer?.files[0]);
  }

  protected save(): void {
    const document = this.uploaded();

    if (!document || this.saving()) {
      return;
    }

    const title = this.title().trim();

    if (!title) {
      this.error.set('A title is required.');
      return;
    }

    const expiryDate = this.expiryDate();
    const choice = this.reminderChoice();
    const remindAt =
      expiryDate && choice !== null
        ? reminderDate(expiryDate, choice, this.customReminder())
        : null;

    if (choice !== null && !remindAt) {
      this.error.set('Choose a reminder date and time that has not passed.');
      return;
    }

    this.analysis?.unsubscribe();
    this.analyzing.set(false);
    this.saving.set(true);
    this.error.set(null);

    this.documentService
      .update(document.id, {
        title,
        category: this.category().trim() || null,
        description: this.description().trim() || null,
        expiryDate,
      })
      .pipe(switchMap((saved) => this.addReminder(saved, remindAt)))
      .subscribe({
        next: (saved) => this.saved.emit(saved),
        error: () => {
          this.saving.set(false);
          this.error.set('Could not save the details. Please try again.');
        },
      });
  }

  // The document is already saved here, so a failed reminder must not look like a failed save.
  private addReminder(document: DocumentDto, remindAt: string | null): Observable<SavedDocument> {
    if (!remindAt) {
      return of({ document, reminder: 'none' });
    }

    return this.eventService.getAll().pipe(
      switchMap((events) => {
        const event = events.find((candidate) => candidate.documentId === document.id);

        if (!event) {
          throw new Error('The document has no event.');
        }

        return this.reminderService.create({
          eventId: event.id,
          documentId: null,
          reminderDate: remindAt,
        });
      }),
      map((reminder): SavedDocument => ({ document, reminder: { date: reminder.reminderDate } })),
      catchError(() => of<SavedDocument>({ document, reminder: 'failed' })),
    );
  }

  protected cancel(): void {
    const document = this.uploaded();

    if (this.uploading() || this.saving()) {
      return;
    }

    if (!document) {
      this.closed.emit();
      return;
    }

    void this.confirmation.confirm({
      title: 'Discard document?',
      description: `"${document.fileName}" will not be saved.`,
      confirmLabel: 'Discard',
      cancelLabel: 'Keep editing',
      destructive: true,
      onConfirm: () => {
        if (this.analyzing()) {
          this.analysis?.unsubscribe();
          this.analyzing.set(false);
          this.notice.set(null);
          this.canReadAgain.set(true);
        }
        this.documentService.delete(document.id).subscribe({
          next: () => this.closed.emit(),
          error: () => this.error.set('Could not discard the document. Please try again.'),
        });
      },
    });
  }

  private upload(file: File | undefined): void {
    if (!file) {
      return;
    }

    if (file.size > MAX_FILE_BYTES) {
      this.error.set('The file is larger than 10 MB. Choose a smaller one.');
      return;
    }

    const title = this.titleFrom(file.name);

    this.error.set(null);
    this.fileName.set(file.name);
    this.uploading.set(true);

    this.documentService
      .create({ title, category: null, description: null, expiryDate: null, file })
      .subscribe({
        next: (document) => {
          if (this.destroyRef.destroyed) {
            return;
          }

          this.uploading.set(false);
          this.title.set(title);
          this.suggested.title = title;
          this.uploaded.set(document);
          this.analyze(document.id);
        },
        error: (err: HttpErrorResponse) => {
          this.uploading.set(false);
          this.error.set(
            (err.status === 413 && err.error?.error) ||
              'Upload failed. Check that the file is a PDF or an image and try again.',
          );
        },
      });
  }

  protected readAgain(id: number): void {
    if (!this.analyzing() && !this.saving()) {
      this.analyze(id);
    }
  }

  private analyze(id: number): void {
    this.analyzing.set(true);

    this.analysis = this.documentService
      .analyze(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          this.analyzing.set(false);
          this.notice.set(result.notice ?? null);
          this.canReadAgain.set(!!result.notice);
          this.fillIn(result);
        },
        error: () => {
          this.analyzing.set(false);
          this.notice.set(null);
          this.canReadAgain.set(true);
        },
      });
  }

  // Never replaces what the user has already typed.
  private fillIn(result: DocumentAnalysisDto): void {
    if (!result.title && !result.category && !result.description && !result.expiryDate) {
      return;
    }

    const found = {
      title: result.title || this.titleFrom(this.fileName()),
      category: result.category ?? '',
      description: result.description ?? '',
      expiry: toDateInput(result.expiryDate),
    };

    for (const field of ['title', 'category', 'description', 'expiry'] as const) {
      if (this[field]() === this.suggested[field]) {
        this[field].set(found[field]);
        this.suggested[field] = found[field];
      }
    }

    this.analyzedExpiry.set(result.expiryDate);
    this.filledIn.set(true);
  }

  private titleFrom(fileName: string): string {
    return fileName.replace(/(?<=.)\.[^.]*$/, '');
  }
}

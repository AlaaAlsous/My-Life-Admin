import { DatePipe } from '@angular/common';
import { Component, computed, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { forkJoin } from 'rxjs';
import { EventService } from '../events/event.service';
import { ReminderPanel } from '../events/reminder-panel';
import { ReminderService } from '../events/reminder.service';
import { DocumentDto } from '../models/document.dto';
import { EventDto } from '../models/event.dto';
import { ReminderDto } from '../models/reminder.dto';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { fromDateInput, toDateInput } from '../shared/dates/dates';
import { DueBadge } from '../shared/dates/due-badge';
import { ErrorState } from '../shared/states/error-state';
import { LoadingState } from '../shared/states/loading-state';
import { DocumentService } from './document.service';

@Component({
  selector: 'app-document-viewer-page',
  imports: [DatePipe, DueBadge, RouterLink, ErrorState, LoadingState, ReminderPanel],
  templateUrl: './document-viewer-page.html',
})
export class DocumentViewerPage implements OnInit, OnDestroy {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly documentService = inject(DocumentService);
  private readonly eventService = inject(EventService);
  private readonly reminderService = inject(ReminderService);
  private readonly sanitizer = inject(DomSanitizer);
  private readonly confirmation = inject(ConfirmationService);

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly document = signal<DocumentDto | null>(null);

  protected readonly previewUrl = signal<string | null>(null);
  protected readonly previewLoading = signal(false);

  protected readonly event = signal<EventDto | null>(null);
  protected readonly reminder = signal<ReminderDto | undefined>(undefined);
  protected readonly reminderLoading = signal(false);
  protected readonly reminderFailed = signal(false);

  protected readonly editing = signal(false);
  protected readonly saving = signal(false);
  protected readonly saved = signal(false);
  protected readonly saveError = signal<string | null>(null);
  protected readonly title = signal('');
  protected readonly category = signal('');
  protected readonly description = signal('');
  protected readonly expiry = signal('');
  protected readonly actionError = signal<string | null>(null);

  protected readonly isPdf = computed(
    () => this.document()?.fileName.toLowerCase().endsWith('.pdf') ?? false,
  );

  protected readonly previewSrc = computed<SafeResourceUrl | null>(() => {
    const url = this.previewUrl();
    return url ? this.sanitizer.bypassSecurityTrustResourceUrl(url) : null;
  });

  ngOnInit(): void {
    this.load();
  }

  ngOnDestroy(): void {
    this.revokePreview();
  }

  protected load(): void {
    const id = this.documentId();

    if (id === null) {
      this.loading.set(false);
      this.failed.set(true);
      return;
    }

    this.loading.set(true);
    this.failed.set(false);

    this.documentService.getById(id).subscribe({
      next: (document) => {
        this.document.set(document);
        this.loading.set(false);
        this.loadPreview(id);
        this.loadReminder(id);
      },
      error: () => {
        this.loading.set(false);
        this.failed.set(true);
      },
    });
  }

  protected startEditing(): void {
    const document = this.document();

    if (!document) {
      return;
    }

    this.title.set(document.title);
    this.category.set(document.category ?? '');
    this.description.set(document.description ?? '');
    this.expiry.set(toDateInput(document.expiryDate));
    this.saveError.set(null);
    this.saved.set(false);
    this.editing.set(true);
  }

  protected cancelEditing(): void {
    this.editing.set(false);
    this.saveError.set(null);
  }

  protected save(): void {
    const id = this.documentId();

    if (id === null) {
      return;
    }

    const title = this.title().trim();

    if (!title) {
      this.saveError.set('A title is required.');
      return;
    }

    this.saving.set(true);
    this.saveError.set(null);

    this.documentService
      .update(id, {
        title,
        category: this.category().trim() || null,
        description: this.description().trim() || null,
        expiryDate: fromDateInput(this.expiry(), this.document()?.expiryDate),
      })
      .subscribe({
        next: (updated) => {
          this.saving.set(false);
          this.document.set(updated);
          this.saved.set(true);
          this.editing.set(false);
          this.loadReminder(id);
        },
        error: () => {
          this.saving.set(false);
          this.saveError.set('Could not save the details. Please try again.');
        },
      });
  }

  protected deleteDocument(): void {
    const id = this.documentId();

    if (id === null) {
      return;
    }

    const document = this.document();

    void this.confirmation.confirm({
      title: 'Delete document?',
      description: document
        ? `"${document.title}" will be permanently deleted. This cannot be undone.`
        : 'This document will be permanently deleted. This cannot be undone.',
      confirmLabel: 'Delete',
      cancelLabel: 'Cancel',
      destructive: true,
      onConfirm: () => {
        this.documentService.delete(id).subscribe({
          next: () => this.router.navigateByUrl('/documents'),
          error: () => this.actionError.set('Could not delete the document. Please try again.'),
        });
      },
    });
  }

  protected openFile(): void {
    const url = this.previewUrl();

    if (url) {
      window.open(url, '_blank', 'noopener');
    }
  }

  protected download(): void {
    const id = this.documentId();
    const document = this.document();

    if (id === null || !document) {
      return;
    }

    this.documentService.downloadFile(id).subscribe({
      next: (blob) => this.saveBlob(blob, document.fileName),
      error: () => this.actionError.set('Download failed. Please try again.'),
    });
  }

  protected loadReminder(id: number): void {
    this.reminderFailed.set(false);
    this.reminderLoading.set(true);

    forkJoin([this.eventService.getAll(), this.reminderService.getAll()]).subscribe({
      next: ([events, reminders]) => {
        this.reminderLoading.set(false);
        const event = events.find((candidate) => candidate.documentId === id) ?? null;
        this.event.set(event);
        this.reminder.set(
          event ? reminders.find((candidate) => candidate.eventId === event.id) : undefined,
        );
      },
      error: () => {
        this.reminderLoading.set(false);
        this.reminderFailed.set(true);
      },
    });
  }

  private loadPreview(id: number): void {
    this.previewLoading.set(true);

    this.documentService.downloadFile(id).subscribe({
      next: (blob) => {
        this.revokePreview();
        this.previewUrl.set(URL.createObjectURL(blob));
        this.previewLoading.set(false);
      },
      error: () => this.previewLoading.set(false),
    });
  }

  private revokePreview(): void {
    const url = this.previewUrl();

    if (url) {
      URL.revokeObjectURL(url);
      this.previewUrl.set(null);
    }
  }

  private saveBlob(blob: Blob, fileName: string): void {
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url);
  }

  private documentId(): number | null {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    return Number.isInteger(id) && id > 0 ? id : null;
  }
}

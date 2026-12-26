import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, signal, untracked } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthTokenService } from '../auth/auth-token.service';
import { DocumentDto } from '../models/document.dto';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';
import { daysUntil } from '../shared/dates/dates';
import { DueBadge } from '../shared/dates/due-badge';
import { PageHeader } from '../shared/page-header/page-header';
import { EmptyState } from '../shared/states/empty-state';
import { FileTile } from '../shared/tiles/file-tile';
import { ErrorState } from '../shared/states/error-state';
import { LoadingState } from '../shared/states/loading-state';
import { AddDocumentDialog, SavedDocument } from './add-document-dialog';
import { DocumentService } from './document.service';

type SortBy = 'added' | 'expiry' | 'title';

// What expires next comes first, then what has expired, then documents without a date.
function expiryRank({ expiryDate }: DocumentDto): number {
  if (!expiryDate) return Number.MAX_SAFE_INTEGER;

  const time = new Date(expiryDate).getTime();
  return daysUntil(expiryDate) >= 0 ? time : Number.MAX_SAFE_INTEGER / 2 - time;
}

const sortOrders: Record<SortBy, (a: DocumentDto, b: DocumentDto) => number> = {
  added: (a, b) => new Date(b.uploadedAt).getTime() - new Date(a.uploadedAt).getTime(),
  expiry: (a, b) => expiryRank(a) - expiryRank(b),
  title: (a, b) => a.title.localeCompare(b.title),
};

@Component({
  selector: 'app-documents-page',
  imports: [
    AddDocumentDialog,
    DatePipe,
    DueBadge,
    EmptyState,
    ErrorState,
    FileTile,
    LoadingState,
    PageHeader,
    RouterLink,
  ],
  templateUrl: './documents-page.html',
})
export class DocumentsPage {
  private readonly documentService = inject(DocumentService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly authTokenService = inject(AuthTokenService);

  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly documents = signal<DocumentDto[]>([]);

  protected readonly adding = signal(false);
  protected readonly saved = signal<SavedDocument | null>(null);
  protected readonly actionError = signal<string | null>(null);

  protected readonly searchQuery = signal('');
  protected readonly selectedCategory = signal('');
  protected readonly sortBy = signal<SortBy>('added');

  protected readonly filteredDocuments = computed(() => {
    const query = this.searchQuery().trim().toLowerCase();
    const category = this.selectedCategory();

    return this.documents()
      .filter(
        (document) =>
          document.title.toLowerCase().includes(query) &&
          (!category || document.category === category),
      )
      .sort(sortOrders[this.sortBy()]);
  });

  protected readonly categories = computed(() =>
    [
      ...new Set(
        this.documents()
          .map((document) => document.category)
          .filter((category): category is string => !!category),
      ),
    ].sort(),
  );

  constructor() {
    if (inject(ActivatedRoute).snapshot.queryParamMap.has('add')) {
      this.adding.set(true);
      void inject(Router).navigate([], { replaceUrl: true });
    }

    effect(() => {
      if (this.authTokenService.isLoggedIn()) {
        untracked(() => this.load());
      } else {
        untracked(() => {
          this.documents.set([]);
          this.loading.set(false);
        });
      }
    });
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.documentService.getAll().subscribe({
      next: (documents) => {
        this.documents.set(documents);
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected openAddDialog(): void {
    this.saved.set(null);
    this.actionError.set(null);
    this.adding.set(true);
  }

  protected onSaved(saved: SavedDocument): void {
    this.adding.set(false);
    this.clearFilters();
    this.saved.set(saved);
    this.load();
  }

  protected clearFilters(): void {
    this.searchQuery.set('');
    this.selectedCategory.set('');
  }

  protected download(document: DocumentDto): void {
    this.actionError.set(null);
    this.documentService.downloadFile(document.id).subscribe({
      next: (blob) => this.saveBlob(blob, document.fileName),
      error: () => this.actionError.set('Download failed. Please try again.'),
    });
  }

  protected deleteDocument(document: DocumentDto): void {
    void this.confirmation.confirm({
      title: 'Delete document?',
      description: `"${document.title}" will be permanently deleted. This cannot be undone.`,
      confirmLabel: 'Delete',
      cancelLabel: 'Cancel',
      destructive: true,
      onConfirm: () => {
        this.actionError.set(null);
        this.saved.set(null);
        this.documentService.delete(document.id).subscribe({
          next: () => this.load(),
          error: () => this.actionError.set('Could not delete the document. Please try again.'),
        });
      },
    });
  }

  private saveBlob(blob: Blob, fileName: string): void {
    const url = URL.createObjectURL(blob);
    const link = document.createElement('a');
    link.href = url;
    link.download = fileName;
    link.click();
    URL.revokeObjectURL(url);
  }
}

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter } from '@angular/router';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { AddDocumentDialog } from './add-document-dialog';
import { DocumentsPage } from './documents-page';
import { AuthTokenService } from '../auth/auth-token.service';
import { ConfirmationService } from '../shared/confirmation/confirmation.service';

describe('DocumentsPage', () => {
  const documentsUrl = 'http://localhost:5076/api/documents/';

  it('loads documents when the user logs in after the page is created', () => {
    const { fixture, http, tokenService } = setup(false);
    http.expectNone(documentsUrl);

    tokenService.setToken('test-token');
    fixture.detectChanges();

    http.expectOne(documentsUrl).flush([]);
  });

  function setup(loggedIn = true) {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const tokenService = TestBed.inject(AuthTokenService);
    if (loggedIn) {
      tokenService.setToken('test-token');
    }
    const fixture = TestBed.createComponent(DocumentsPage);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    return { fixture, http, tokenService, el: fixture.nativeElement as HTMLElement };
  }

  afterEach(() => {
    localStorage.clear();
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('loads and renders the document list', async () => {
    const { fixture, http, el } = setup();
    http.expectOne(documentsUrl).flush([
      {
        id: 1,
        title: 'Passport',
        fileName: 'passport.pdf',
        description: null,
        category: 'Identity',
        expiryDate: null,
        uploadedAt: '2026-06-01T00:00:00Z',
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.textContent).toContain('Passport');
    expect(el.textContent).toContain('passport.pdf');
    expect(el.textContent).toContain('Identity');
  });

  it('triggers a blob download', async () => {
    const { fixture, http, el } = setup();
    http.expectOne(documentsUrl).flush([
      {
        id: 1,
        title: 'Passport',
        fileName: 'passport.pdf',
        description: null,
        category: null,
        expiryDate: null,
        uploadedAt: '2026-06-01T00:00:00Z',
      },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    const blob = new Blob(['contents'], { type: 'application/pdf' });
    const createObjectURL = vi.fn(() => 'blob:download');
    const revokeObjectURL = vi.fn();
    vi.stubGlobal('URL', { createObjectURL, revokeObjectURL });
    const anchorClick = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});

    el.querySelector<HTMLButtonElement>('ul button')!.click();
    const downloadRequest = http.expectOne(`${documentsUrl}1/file`);
    expect(downloadRequest.request.responseType).toBe('blob');
    downloadRequest.flush(blob);

    expect(createObjectURL).toHaveBeenCalledWith(blob);
    expect(anchorClick).toHaveBeenCalled();
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:download');
  });

  const doc = {
    id: 1,
    title: 'Passport',
    fileName: 'passport.pdf',
    description: null,
    category: null,
    expiryDate: null,
    uploadedAt: '2026-06-01T00:00:00Z',
  };

  it('does not delete when the confirmation is cancelled', async () => {
    const { fixture, http, el } = setup();
    http.expectOne(documentsUrl).flush([doc]);
    await fixture.whenStable();
    fixture.detectChanges();

    el.querySelector<HTMLButtonElement>('ul li button:last-child')!.click();
    TestBed.inject(ConfirmationService).cancel();

    http.expectNone(`${documentsUrl}1`);
    expect(TestBed.inject(ConfirmationService).state()).toBeNull();
  });

  it('reloads the list after confirming deletion of a document', async () => {
    const { fixture, http, el } = setup();
    http.expectOne(documentsUrl).flush([doc]);
    await fixture.whenStable();
    fixture.detectChanges();

    el.querySelector<HTMLButtonElement>('ul li button:last-child')!.click();
    const confirmation = TestBed.inject(ConfirmationService);
    expect(confirmation.state()?.title).toBe('Delete document?');
    http.expectNone(`${documentsUrl}1`);

    confirmation.accept();
    const deleteRequest = http.expectOne(`${documentsUrl}1`);
    expect(deleteRequest.request.method).toBe('DELETE');
    deleteRequest.flush(null);

    http.expectOne(documentsUrl).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(el.textContent).toContain('No documents yet');
  });

  it('sorts by what expires next, with expired and undated documents last', async () => {
    const { fixture, http, el } = setup();
    const inDays = (days: number) => new Date(Date.now() + days * 86_400_000).toISOString();
    http.expectOne(documentsUrl).flush([
      { ...doc, id: 1, title: 'Undated', expiryDate: null },
      { ...doc, id: 2, title: 'Expired', expiryDate: inDays(-9) },
      { ...doc, id: 3, title: 'Later', expiryDate: inDays(90) },
      { ...doc, id: 4, title: 'Soon', expiryDate: inDays(3) },
    ]);
    await fixture.whenStable();
    fixture.detectChanges();

    const select = el.querySelector<HTMLSelectElement>('#document-sort')!;
    select.value = 'expiry';
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();

    const text = el.querySelector('ul')!.textContent!;
    const order = ['Soon', 'Later', 'Expired', 'Undated'].map((title) => text.indexOf(title));
    expect(order).toEqual([...order].sort((a, b) => a - b));
  });

  it('opens the add dialog and reloads the list when a document is saved', async () => {
    const { fixture, http, el } = setup();
    http.expectOne(documentsUrl).flush([]);
    await fixture.whenStable();
    fixture.detectChanges();

    Array.from(el.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Add document')!
      .click();
    fixture.detectChanges();

    const dialog = fixture.debugElement.query(By.directive(AddDocumentDialog))
      .componentInstance as AddDocumentDialog;
    dialog.saved.emit({ document: doc, reminder: { date: '2030-01-06T11:00:00Z' } });
    fixture.detectChanges();

    http.expectOne(documentsUrl).flush([doc]);
    expect(el.querySelector('app-add-document-dialog')).toBeNull();
    expect(el.textContent).toContain('The document was saved.');
    expect(el.textContent).toContain('We email you on Jan 6, 2030.');
  });
});

import { type Page, expect } from '@playwright/test';

/** Ett datum `days` dagar framåt (YYYY-MM-DD) i lokal tid. Kan passera månadsskiftet. */
export function dateInDays(days: number): string {
  const date = new Date();
  date.setDate(date.getDate() + days);
  return toDateInput(date);
}

/** Samma dag som `dateInDays`, så som appen visar den: Jan 6, 2027. */
export function shortDate(days: number): string {
  return new Date(`${dateInDays(days)}T12:00:00`).toLocaleDateString('en-US', { dateStyle: 'medium' });
}

function toDateInput(date: Date): string {
  const pad = (n: number) => n.toString().padStart(2, '0');
  return `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;
}

export interface UploadOptions {
  title: string;
  category?: string;
  description?: string;
  /** YYYY-MM-DD */
  expiry?: string;
  /** Valet i listan, till exempel '1 week before'. Utan värde skapas ingen påminnelse. */
  reminder?: string;
  fileName?: string;
}

/**
 * Lägger till ett dokument via dialogen på /documents och väntar tills det
 * dyker upp i listan. Förutsätter att användaren redan är inloggad.
 */
export async function uploadDocument(page: Page, options: UploadOptions): Promise<void> {
  await page.goto('/documents');
  await page.getByRole('button', { name: 'Add document' }).click();
  await page.locator('#doc-file').setInputFiles({
    name: options.fileName ?? 'document.pdf',
    mimeType: 'application/pdf',
    buffer: Buffer.from('%PDF-1.4 E2E test', 'utf-8'),
  });

  const dialog = page.getByRole('dialog', { name: 'Check the details' });
  await dialog.locator('#doc-title').fill(options.title);
  if (options.category) {
    await dialog.locator('#doc-category').fill(options.category);
  }
  if (options.description) {
    await dialog.locator('#doc-description').fill(options.description);
  }
  if (options.expiry) {
    await dialog.locator('#doc-expiry').fill(options.expiry);
    await dialog.locator('#doc-reminder').selectOption({ label: options.reminder ?? 'No reminder' });
  }
  await dialog.getByRole('button', { name: 'Save document' }).click();

  await expect(page.getByText(options.title)).toBeVisible();
}

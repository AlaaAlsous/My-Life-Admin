import { test, expect, type Page } from './fixtures';
import { uniqueUser, register } from './auth.helpers';
import { uploadDocument } from './documents.helpers';

test.use({ viewport: { width: 390, height: 600 } });

const failure = { status: 500, json: {} };

async function failOn(page: Page, url: RegExp, method: string): Promise<void> {
  await page.route(url, (route) =>
    route.request().method() === method ? route.fulfill(failure) : route.fallback(),
  );
}

test.describe('Fel syns där användaren är', () => {
  test('AI-gränsen syns vid skrivfältet i en lång chatt', async ({ page }) => {
    await register(page, uniqueUser('error-chat'));
    const title = `Lång chatt ${Date.now()}`;
    await uploadDocument(page, { title });

    const history = Array.from({ length: 40 }, (_, i) => ({
      id: i + 1,
      role: i % 2 ? 'assistant' : 'user',
      content: `Meddelande ${i + 1}`,
      createdAt: '2026-01-01T00:00:00Z',
    }));
    const limit = 'You have used all AI requests for today. Try again tomorrow.';
    await page.route(/\/api\/chat\/history/, (route) => route.fulfill({ json: history }));
    await page.route(/\/api\/chat\/$/, (route) =>
      route.fulfill({ status: 429, json: { error: limit } }),
    );

    await page.locator('li', { hasText: title }).getByRole('link').click();
    await page.getByRole('button', { name: 'Ask AI' }).click();
    await expect(page.getByText('Meddelande 40')).toBeInViewport();

    await page.locator('#chat-input').fill('Hej');
    await page.getByRole('button', { name: 'Send' }).click();

    await expect(page.getByText(limit)).toBeInViewport({ ratio: 1 });
    await expect(page.locator('#chat-input')).toBeInViewport({ ratio: 1 });
    await expect(page.locator('#chat-input')).toHaveValue('Hej');
  });

  test('fel syns vid Spara när ett dokument läggs till och redigeras', async ({ page }) => {
    await register(page, uniqueUser('error-save'));
    const title = `Spara ${Date.now()}`;
    await uploadDocument(page, { title });

    await page.getByRole('button', { name: 'Add document' }).click();
    await page.locator('#doc-file').setInputFiles({
      name: 'document.pdf',
      mimeType: 'application/pdf',
      buffer: Buffer.from('%PDF-1.4 E2E test', 'utf-8'),
    });
    await page.locator('#doc-title').fill('');
    await page.getByRole('button', { name: 'Save document' }).click();
    await expect(page.getByText('A title is required.')).toBeInViewport({ ratio: 1 });

    await failOn(page, /\/api\/documents\/\d+$/, 'DELETE');
    await page.getByRole('button', { name: 'Close', exact: true }).click();
    await page.getByRole('button', { name: 'Discard' }).click();
    await expect(page.getByText('Could not discard the document.')).toBeInViewport({ ratio: 1 });

    await page.goto('/documents');
    await page.getByRole('link', { name: new RegExp(title) }).click();
    await page.getByRole('button', { name: 'Edit' }).click();
    await page.locator('#viewer-title').fill('');
    await page.locator('#viewer-title').press('Enter');
    await expect(page.getByText('A title is required.')).toBeInViewport({ ratio: 1 });
  });

  test('fel syns när ett dokument långt ner i listan inte kan tas bort', async ({ page }) => {
    await page.setViewportSize({ width: 1280, height: 600 });
    await register(page, uniqueUser('error-list'));

    const documents = Array.from({ length: 40 }, (_, i) => ({
      id: i + 1,
      title: `Dokument ${i + 1}`,
      fileName: 'document.pdf',
      description: null,
      category: null,
      expiryDate: null,
      uploadedAt: new Date(2026, 0, 40 - i).toISOString(),
    }));
    await page.route(/\/api\/documents\/$/, (route) => route.fulfill({ json: documents }));
    await failOn(page, /\/api\/documents\/40$/, 'DELETE');

    await page.goto('/documents');
    await page.getByRole('button', { name: 'Delete Dokument 40' }).click();
    await page.getByRole('button', { name: 'Delete', exact: true }).click();

    const error = page.getByRole('alert').filter({ hasText: 'Could not delete the document.' });
    await expect(error).toBeInViewport({ ratio: 1 });
    for (const width of [1280, 1024, 900, 768]) {
      await page.setViewportSize({ width, height: 600 });
      await page.getByRole('button', { name: 'Delete Dokument 40' }).scrollIntoViewIfNeeded();
      const header = (await page.getByRole('banner').boundingBox())!;
      expect((await error.boundingBox())!.y).toBeGreaterThanOrEqual(header.y + header.height);
    }
  });

  test('fel syns i kalenderns dialog när en händelse inte kan sparas', async ({ page }) => {
    await register(page, uniqueUser('error-event'));
    const event = {
      id: 1,
      userId: 1,
      documentId: null,
      title: 'Tandläkare',
      description: null,
      category: 'Health',
      eventDate: new Date(Date.now() + 5 * 86_400_000).toISOString(),
      createdAt: '2026-01-01T00:00:00Z',
    };
    await page.route(/\/api\/events\//, (route) => route.fulfill({ json: [event] }));
    await failOn(page, /\/api\/events\/1$/, 'PUT');

    await page.goto('/events');
    await page.getByRole('button', { name: /Tandläkare/ }).click();
    await page.setViewportSize({ width: 390, height: 420 });
    await page.getByRole('button', { name: 'Edit' }).click();
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(page.getByText('Could not update event.')).toBeInViewport({ ratio: 1 });
  });
});

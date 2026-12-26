import { test, expect } from './fixtures';
import { uniqueUser, register, logout } from './auth.helpers';
import { uploadDocument } from './documents.helpers';

test.describe('Åtkomst', () => {
  for (const path of ['/dashboard', '/documents', '/events', '/settings']) {
    test(`skickar utloggade besökare från ${path} till startsidan`, async ({ page }) => {
      await page.goto(path);

      await expect(page.getByRole('button', { name: 'Get Started' }).first()).toBeVisible();
      await expect(page).toHaveURL(/\/$/);
    });
  }

  test('visar inte en annan användares dokument', async ({ page }) => {
    await register(page, uniqueUser('owner'));
    const title = `Hemligt ${Date.now()}`;
    await uploadDocument(page, { title });
    await page.locator('li', { hasText: title }).getByRole('link').click();
    await expect(page.getByRole('heading', { name: title })).toBeVisible();
    const documentUrl = page.url();
    await logout(page);

    await register(page, uniqueUser('other'));
    await page.goto(documentUrl);
    await expect(page.getByRole('alert')).toBeVisible();
    await expect(page.getByText(title)).toBeHidden();

    await page.goto('/documents');
    await expect(page.getByText('No documents yet')).toBeVisible();
  });
});

import { test, expect, type Page, type Locator } from './fixtures';
import { uniqueUser, register } from './auth.helpers';
import { uploadDocument, dateInDays } from './documents.helpers';

// Öppnar detaljpanelen för dokumentets automatiskt skapade kalenderhändelse.
async function openEventDetails(page: Page, title: string): Promise<Locator> {
  await page.goto('/events');
  const allEvents = page.locator('section[aria-labelledby="all-events-heading"]');
  await allEvents.getByRole('button', { name: new RegExp(title) }).first().click();
  return page.getByRole('dialog', { name: title });
}

test.describe('Events & påminnelser', () => {
  test('visar händelsedetaljer när man väljer en händelse', async ({ page }) => {
    await register(page, uniqueUser('event'));

    const title = `Event ${Date.now()}`;
    await uploadDocument(page, { title, category: 'Travel', expiry: dateInDays(60) });

    const details = await openEventDetails(page, title);
    await expect(details.getByRole('heading', { name: new RegExp(title) }).first()).toBeVisible();
    await expect(details.getByText('Travel')).toBeVisible();
    await expect(details.getByText('Expires', { exact: true })).toBeVisible();
  });

  test('skapar, uppdaterar och raderar en påminnelse', async ({ page }) => {
    await register(page, uniqueUser('reminder'));

    const title = `Reminder ${Date.now()}`;
    await uploadDocument(page, { title, expiry: dateInDays(60) });

    const details = await openEventDetails(page, title);

    // Skapa en påminnelse.
    await details.getByLabel('When should we email you?').selectOption({ label: '1 week before' });
    await details.getByRole('button', { name: 'Add reminder' }).click();
    await expect(page.getByText('Reminder created successfully.')).toBeVisible();

    // Uppdatera påminnelsen.
    await details.getByLabel('Change reminder').selectOption({ label: '1 month before' });
    await details.getByRole('button', { name: 'Update reminder' }).click();
    await expect(page.getByText('Reminder updated successfully.')).toBeVisible();

    // Radera påminnelsen (med bekräftelsedialog).
    await details.getByRole('button', { name: 'Delete reminder' }).click();
    const confirm = page.getByRole('alertdialog');
    await expect(confirm).toContainText('Delete reminder?');
    await confirm.getByRole('button', { name: 'Delete', exact: true }).click();
    await expect(page.getByText('Reminder deleted successfully.')).toBeVisible();
  });

  test('öppnar händelsen från månadsvyn', async ({ page }) => {
    await register(page, uniqueUser('month-event'));
    const title = `Today ${Date.now()}`;
    await uploadDocument(page, { title, expiry: dateInDays(0) });

    await page.goto('/events');
    await page.getByRole('button', { name: 'Month', exact: true }).click();
    await page.locator('section[aria-label="Event calendar"]').getByRole('button', { name: title }).click();

    const details = page.getByRole('dialog', { name: title });
    await expect(details).toBeVisible();
    await page.keyboard.press('Escape');
    await expect(details).toBeHidden();
  });

  test('navigerar mellan månader i kalendern', async ({ page }) => {
    await register(page, uniqueUser('month'));
    await page.goto('/events');
    await page.getByRole('button', { name: 'Month', exact: true }).click();

    const calendar = page.locator('section[aria-label="Event calendar"]');
    const now = new Date();
    const nextMonth = new Date(now.getFullYear(), now.getMonth() + 1, 1);
    const nextLabel = nextMonth.toLocaleString('en-US', { month: 'long', year: 'numeric' });

    await calendar.getByRole('button', { name: 'Next month' }).click();
    await expect(calendar.getByRole('heading', { name: nextLabel })).toBeVisible();
  });
});

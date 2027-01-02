import { test, expect } from './fixtures';
import { uniqueUser, register } from './auth.helpers';
import { uploadDocument, dateInDays } from './documents.helpers';

test.describe('Calendar', () => {
  test('visar ett dokuments utgångsdatum i kalendern', async ({ page }) => {
    await register(page, uniqueUser('cal'));
    const title = `Insurance ${Date.now()}`;
    await uploadDocument(page, { title, expiry: dateInDays(7) });

    await page.goto('/events');
    // Händelsen skapas automatiskt med titeln "<titel>".
    const allEvents = page.locator('section[aria-labelledby="all-events-heading"]');
    await expect(
      allEvents.getByRole('button', { name: new RegExp(title) }).first(),
    ).toBeVisible();
  });
});

test.describe('Settings', () => {
  test('ändrar e-postinställning (sparas direkt)', async ({ page }) => {
    await register(page, uniqueUser('settings'));
    await page.goto('/settings');

    const email = page.locator('#setting-email');
    const before = await email.isChecked();
    await page.getByText('Email notifications', { exact: true }).click();

    await expect(page.getByText('Your settings have been saved.')).toBeVisible();
    await expect(email).toBeChecked({ checked: !before });
  });

  test('växlar mörkt läge (sparas direkt)', async ({ page }) => {
    await register(page, uniqueUser('dark'));
    await page.goto('/settings');

    const dark = page.locator('#setting-dark-mode');
    const before = await dark.isChecked();
    const htmlDarkBefore = await page.locator('html').evaluate((el) => el.classList.contains('dark'));
    await page.getByText('Dark mode', { exact: true }).click();

    // Temat tillämpas direkt och valet sparas.
    await expect(page.getByText('Your settings have been saved.')).toBeVisible();
    await expect(dark).toBeChecked({ checked: !before });
    const htmlDarkAfter = await page.locator('html').evaluate((el) => el.classList.contains('dark'));
    expect(htmlDarkAfter).toBe(!htmlDarkBefore);
  });

  test('ändringar finns kvar efter omladdning', async ({ page }) => {
    await register(page, uniqueUser('persist'));
    await page.goto('/settings');

    const before = await page.locator('#setting-email').isChecked();
    await page.getByText('Email notifications', { exact: true }).click();
    await expect(page.getByText('Your settings have been saved.')).toBeVisible();

    // Ladda om -> ändringen ska finnas kvar (den sparades direkt).
    await page.reload();
    await expect(page.locator('#setting-email')).toBeChecked({ checked: !before });
  });
});
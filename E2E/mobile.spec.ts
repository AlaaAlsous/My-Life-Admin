import { test, expect } from './fixtures';
import { uniqueUser, register } from './auth.helpers';
import { uploadDocument } from './documents.helpers';

test.use({ viewport: { width: 390, height: 844 } });

test.describe('Mobil', () => {
  test('når alla sidor, chatten och utloggning från menyn längst ner', async ({ page }) => {
    await register(page, uniqueUser('mobile'));
    const menu = page.getByRole('navigation', { name: 'Main navigation' });

    for (const name of ['Documents', 'Calendar', 'Prices', 'Settings', 'Home']) {
      await menu.getByRole('link', { name }).click();
      await expect(menu.getByRole('link', { name })).toHaveAttribute('aria-current', 'page');
      const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
      );
      expect(overflow).toBeLessThanOrEqual(0);
    }

    await menu.getByRole('button', { name: 'Ask AI' }).click();
    await expect(page.getByRole('heading', { name: 'AI assistant' })).toBeVisible();

    await menu.getByRole('link', { name: 'Settings' }).click();
    await page.getByRole('button', { name: 'Log out' }).click();
    await expect(page.getByRole('button', { name: 'Get Started' })).toBeVisible();
  });
});

test.describe('Tidszon', () => {
  test.use({ timezoneId: 'Pacific/Auckland' });

  test('utgångsdatumet ändras inte när andra uppgifter redigeras', async ({ page }) => {
    await register(page, uniqueUser('timezone'));
    const title = `Tid ${Date.now()}`;
    await uploadDocument(page, { title, expiry: '2030-07-13' });
    await page.locator('li', { hasText: title }).getByRole('link').click();

    for (const suffix of ['a', 'b']) {
      await page.getByRole('button', { name: 'Edit' }).click();
      await expect(page.locator('#viewer-expiry')).toHaveValue('2030-07-13');
      await page.locator('#viewer-title').fill(title + suffix);
      await page.getByRole('button', { name: 'Save', exact: true }).click();
      await expect(page.getByRole('heading', { name: title + suffix })).toBeVisible();
      await expect(page.getByText('Jul 13, 2030')).toBeVisible();
    }
  });
});

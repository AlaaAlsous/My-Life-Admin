import { createServer, type Server } from 'node:http';
import type { AddressInfo } from 'node:net';
import { test, expect } from './fixtures';
import { uniqueUser, register } from './auth.helpers';

test.describe('Priser', () => {
  let shop: Server;
  let shopUrl: string;
  let price: string | null;

  test.beforeEach(async () => {
    price = '1499.00';
    shop = createServer((_, response) => {
      const offers = price === null ? '' : `,"offers":{"price":"${price}","priceCurrency":"SEK"}`;
      response.setHeader('Content-Type', 'text/html; charset=utf-8');
      response.end(
        `<script type="application/ld+json">{"@type":"Product","name":"Köksmixer"${offers}}</script>`,
      );
    });
    await new Promise<void>((done) => shop.listen(0, '127.0.0.1', done));
    shopUrl = `http://127.0.0.1:${(shop.address() as AddressInfo).port}/mixer`;
  });

  test.afterEach(() => {
    shop.close();
  });

  test('bevakar en produkt, visar ett nytt pris och slutar bevaka', async ({ page }) => {
    await register(page, uniqueUser('prices'));
    await page.getByRole('link', { name: 'Prices' }).first().click();
    await expect(page.getByText('No products yet')).toBeVisible();

    await page.getByLabel('Link to the product').fill(shopUrl);
    await page.getByRole('button', { name: 'Watch price' }).click();
    const product = page.getByRole('listitem').filter({ hasText: 'Köksmixer' });
    await expect(product).toContainText('1,499 SEK');

    await page.getByLabel('Link to the product').fill(shopUrl);
    await page.getByRole('button', { name: 'Watch price' }).click();
    await expect(page.getByRole('alert')).toContainText('You already watch this product.');

    price = '999.50';
    await product.getByRole('button', { name: 'Check the price' }).click();
    await expect(product).toContainText('999.50 SEK');
    await expect(product).toContainText('Down from 1,499 SEK');

    price = null;
    await product.getByRole('button', { name: 'Check the price' }).click();
    await expect(product).toContainText('The latest check failed.');
    await page.reload();
    await expect(product).toContainText('999.50 SEK');

    await product.getByRole('button', { name: 'Stop watching' }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: 'Stop watching' }).click();
    await expect(page.getByText('No products yet')).toBeVisible();
  });

  test('förklarar varför en länk inte går att bevaka', async ({ page }) => {
    await register(page, uniqueUser('prices-error'));
    await page.goto('/prices');
    price = null;

    for (const [link, message] of [
      ['inte en länk', 'Paste the full link'],
      [shopUrl, 'We could not find a price'],
    ]) {
      await page.getByLabel('Link to the product').fill(link);
      await page.getByRole('button', { name: 'Watch price' }).click();
      await expect(page.getByRole('alert')).toContainText(message);
    }
  });

  test('ryms i mobilen', async ({ page }) => {
    await page.setViewportSize({ width: 320, height: 640 });
    await register(page, uniqueUser('prices-mobile'));
    await page.goto('/prices');
    await page.getByLabel('Link to the product').fill(shopUrl);
    await page.getByRole('button', { name: 'Watch price' }).click();
    await expect(page.getByRole('listitem').filter({ hasText: 'Köksmixer' })).toBeVisible();

    const overflow = await page.evaluate(
      () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    );
    expect(overflow).toBeLessThanOrEqual(0);
  });
});

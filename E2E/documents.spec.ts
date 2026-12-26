import { test, expect } from './fixtures';
import { uniqueUser, register } from './auth.helpers';
import { uploadDocument, dateInDays, shortDate } from './documents.helpers';

test.describe('Documents: upload & search', () => {
  test('laddar upp ett dokument och hittar det via sök', async ({ page }) => {
    await register(page, uniqueUser('docs'));
    const title = `Passport ${Date.now()}`;
    await uploadDocument(page, { title, category: 'Identity', description: 'E2E-uppladdning' });

    // En sökträff som inte finns -> tom vy.
    await page.locator('#document-search').fill('finns-inte-xyz');
    await expect(page.getByText('No matching documents')).toBeVisible();

    // Sök på rätt titel -> hittas igen.
    await page.locator('#document-search').fill(title);
    await expect(page.getByText(title)).toBeVisible();
  });
});

test.describe('Documents: allt i ett steg', () => {
  test('dokument, händelse och påminnelse skapas samtidigt', async ({ page }) => {
    await register(page, uniqueUser('one-step'));
    const title = `One step ${Date.now()}`;
    await uploadDocument(page, { title, expiry: dateInDays(60), reminder: '1 week before' });
    await expect(page.getByText(`We email you on ${shortDate(53)}`)).toBeVisible();

    // Förnyat dokument: påminnelsen följer med till det nya datumet.
    await page.getByRole('link', { name: 'Open document' }).click();
    const reminder = page.getByRole('region', { name: 'Reminder' });
    await expect(reminder).toContainText(`We email you on ${shortDate(53)}`);
    await page.getByRole('button', { name: 'Edit' }).click();
    await page.locator('#viewer-expiry').fill(dateInDays(90));
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(reminder).toContainText(`We email you on ${shortDate(83)}`);

    await page.goto('/events');
    await expect(page.getByRole('button', { name: new RegExp(title) })).toContainText(`Reminder on ${shortDate(83)}`);

    // Utan datum finns varken händelse eller påminnelse kvar.
    await page.goBack();
    await page.getByRole('button', { name: 'Edit' }).click();
    await page.locator('#viewer-expiry').fill('');
    await page.getByRole('button', { name: 'Save', exact: true }).click();
    await expect(reminder).toContainText('Add an expiry date');
    await page.goto('/dashboard');
    await expect(page.getByText('No reminders')).toBeVisible();
  });
});

test.describe('Documents: filter, download & delete', () => {
  test('filtrerar dokument per kategori', async ({ page }) => {
    await register(page, uniqueUser('filter'));

    const identityTitle = `ID ${Date.now()}`;
    await uploadDocument(page, { title: identityTitle, category: 'Identity' });

    await page.reload();
    const insuranceTitle = `Insurance ${Date.now()}`;
    await uploadDocument(page, { title: insuranceTitle, category: 'Insurance' });

    // Filtrera på "Insurance" -> bara försäkringen syns.
    await page.locator('#category-filter').selectOption('Insurance');
    await expect(page.getByText(insuranceTitle)).toBeVisible();
    await expect(page.getByText(identityTitle)).toBeHidden();

    // Tillbaka till alla kategorier -> båda syns igen.
    await page.locator('#category-filter').selectOption('');
    await expect(page.getByText(identityTitle)).toBeVisible();
    await expect(page.getByText(insuranceTitle)).toBeVisible();
  });

  test('laddar ner ett dokument', async ({ page }) => {
    await register(page, uniqueUser('download'));

    const title = `Download ${Date.now()}`;
    await uploadDocument(page, { title, fileName: 'resume.pdf' });

    const item = page.locator('li', { hasText: title });
    const [download] = await Promise.all([
      page.waitForEvent('download'),
      item.getByRole('button', { name: `Download ${title}`, exact: true }).click(),
    ]);

    expect(download.suggestedFilename()).toBe('resume.pdf');
  });

  test('raderar ett dokument från listan', async ({ page }) => {
    await register(page, uniqueUser('delete'));

    const title = `Delete ${Date.now()}`;
    await uploadDocument(page, { title });

    await page.locator('li', { hasText: title }).getByRole('button', { name: `Delete ${title}`, exact: true }).click();

    // Bekräfta raderingen i dialogen.
    const confirm = page.getByRole('alertdialog');
    await expect(confirm).toContainText('Delete document?');
    await confirm.getByRole('button', { name: 'Delete', exact: true }).click();

    await expect(page.getByText(title, { exact: true })).toBeHidden();
  });

  test('radering av ett dokument tar också bort dess påminnelser', async ({ page }) => {
    await register(page, uniqueUser('cascade'));

    const title = `Cascade ${Date.now()}`;
    await uploadDocument(page, { title, expiry: dateInDays(10) });

    // Skapa en påminnelse på dokumentets kalenderhändelse.
    await page.goto('/events');
    await page
      .locator('section[aria-labelledby="all-events-heading"]')
      .getByRole('button', { name: new RegExp(title) })
      .first()
      .click();
    const details = page.getByRole('dialog', { name: title });
    await details.getByLabel('When should we email you?').selectOption({ label: '1 week before' });
    await details.getByRole('button', { name: 'Add reminder' }).click();
    await expect(page.getByText('Reminder created successfully.')).toBeVisible();

    // Påminnelsen syns på dashboarden under "Latest reminders".
    await page.goto('/dashboard');
    const reminders = page.locator('section', {
      has: page.getByRole('heading', { name: 'Latest reminders' }),
    });
    await expect(reminders.getByText(title)).toBeVisible();

    // Radera dokumentet (med bekräftelse).
    await page.goto('/documents');
    await page.locator('li', { hasText: title }).getByRole('button', { name: `Delete ${title}`, exact: true }).click();
    await page.getByRole('alertdialog').getByRole('button', { name: 'Delete', exact: true }).click();
    await expect(page.getByText(title, { exact: true })).toBeHidden();

    // Påminnelsen ska nu vara borta via cascade – dashboarden visar inga påminnelser.
    await page.goto('/dashboard');
    await expect(page.getByText('No reminders')).toBeVisible();
  });
});
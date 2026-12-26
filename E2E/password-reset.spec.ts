import { readFileSync } from 'node:fs';
import { test, expect, type Page } from './fixtures';
import { uniqueUser, register, login, logout } from './auth.helpers';
import { logFile } from './test-server';

const newPassword = 'NyttLosen456!';

async function requestLink(page: Page, email: string, opener = 'Get Started'): Promise<void> {
  await page.goto('/');
  await page.getByRole('button', { name: opener }).first().click();
  await page.getByRole('button', { name: 'Forgot password?' }).click();

  const dialog = page.getByRole('dialog', { name: 'Reset password' });
  await dialog.locator('#forgot-email').fill(email);
  await dialog.getByRole('button', { name: 'Send link' }).click();
  await expect(dialog.getByText('If the account exists, a link is on its way.')).toBeVisible();
}

function userIdOf(token: string): string {
  const claims = JSON.parse(Buffer.from(token.split('.')[1], 'base64url').toString());
  return claims['http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier'];
}

async function currentUserId(page: Page): Promise<string> {
  const token = await page.evaluate(() => localStorage.getItem('my-life-admin.auth-token'));
  return userIdOf(token!);
}

// Utan SMTP skriver appen länken i loggen. Flera tester kan be om länkar samtidigt.
async function linkFor(userId: string): Promise<string> {
  let link: string | undefined;
  await expect(() => {
    link = readFileSync(logFile, 'utf-8')
      .match(/http\S+#reset=\S+/g)
      ?.find((candidate) => userIdOf(candidate.split('#reset=')[1]) === userId);
    expect(link).toBeDefined();
  }).toPass({ timeout: 10_000 });
  return link!;
}

async function choosePassword(page: Page, link: string, password: string): Promise<void> {
  await page.goto(link);
  const dialog = page.getByRole('dialog', { name: 'Choose a new password' });
  await dialog.locator('#reset-password').fill(password);
  await dialog.locator('#reset-repeat').fill(password);
  await dialog.getByRole('button', { name: 'Save password' }).click();
}

test.describe('Glömt lösenord', () => {
  test('väljer ett nytt lösenord med länken, som bara fungerar en gång', async ({ page }) => {
    const user = uniqueUser('reset');
    await register(page, user);
    const userId = await currentUserId(page);
    await logout(page);

    await requestLink(page, user.email);
    const link = await linkFor(userId);
    await choosePassword(page, link, newPassword);

    await expect(page.getByText('Your password has been changed.')).toBeVisible();
    expect(page.url()).not.toContain('reset=');
    await login(page, { ...user, password: newPassword });
    await logout(page);

    await choosePassword(page, link, 'EttTredje789!');
    await expect(page.getByRole('alert')).toContainText('The link is no longer valid.');
    await expect(page.getByRole('button', { name: 'Send a new link' })).toBeVisible();
  });

  test('ett nytt lösenord loggar ut andra enheter', async ({ page, browser }) => {
    const user = uniqueUser('reset-devices');
    await register(page, user);
    const userId = await currentUserId(page);

    const otherDevice = await browser.newContext({
      storageState: await page.context().storageState(),
    });
    const otherPage = await otherDevice.newPage();
    await otherPage.goto('/dashboard');
    await expect(otherPage.getByText('No documents yet')).toBeVisible();

    await logout(page);
    await requestLink(page, user.email);
    await choosePassword(page, await linkFor(userId), newPassword);
    await expect(page.getByText('Your password has been changed.')).toBeVisible();

    await otherPage.goto('/dashboard');
    await expect(otherPage).toHaveURL(/\/$/);
    await otherDevice.close();
  });

  test('ger samma svar för okänd e-post', async ({ page }) => {
    await requestLink(page, uniqueUser('okand').email, 'Log in');
  });
});

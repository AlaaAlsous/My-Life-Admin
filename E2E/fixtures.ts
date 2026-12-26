import { test as base } from '@playwright/test';
import { clientIpHeader } from './test-server';

export { expect } from '@playwright/test';
export type { Locator, Page } from '@playwright/test';

const byte = () => Math.floor(Math.random() * 256);

// Inloggningsspärren räknar försök per besökare, så varje test är en egen besökare.
export const test = base.extend({
  extraHTTPHeaders: async ({}, use) => {
    await use({ [clientIpHeader]: `10.${byte()}.${byte()}.${byte()}` });
  },
});

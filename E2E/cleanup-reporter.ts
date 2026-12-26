import { rmSync } from 'node:fs';
import type { Reporter } from '@playwright/test/reporter';
import { dataDir } from './test-server';

// onExit körs när appen har stoppats. En globalTeardown körs tidigare, medan databasen är låst.
export default class CleanupReporter implements Reporter {
  printsToStdio(): boolean {
    return false;
  }

  async onExit(): Promise<void> {
    rmSync(dataDir, { recursive: true, force: true, maxRetries: 10, retryDelay: 200 });
  }
}

import { spawn } from 'node:child_process';
import { createWriteStream, mkdirSync, rmSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { baseURL, clientIpHeader, dataDir, logFile } from './test-server.ts';

const root = resolve(import.meta.dirname, '..');
const appDir = join(dataDir, 'app');
const siteDir = join(dataDir, 'site');

function run(command: string, cwd: string): Promise<void> {
  return new Promise((done, fail) => {
    spawn(command, { cwd, shell: true, stdio: 'inherit' }).on('exit', (code) =>
      code === 0 ? done() : fail(new Error(`"${command}" misslyckades (${code})`)),
    );
  });
}

async function main(): Promise<void> {
  rmSync(dataDir, { recursive: true, force: true });
  mkdirSync(dataDir, { recursive: true });

  await Promise.all([
    run(`npm run build -- --output-path "${siteDir}"`, join(root, 'My-Life-Admin-Frontend')),
    run(`dotnet publish -c Release -o "${appDir}"`, join(root, 'My-Life-Admin-Backend')),
  ]);

  // Development läser utvecklarens user-secrets. Blanksteg stänger av dem, så att testerna
  // aldrig skickar riktiga mejl eller använder riktig AI, databas eller lagring.
  const off = ' ';
  const app = spawn('dotnet', ['MyLife-Admin.dll'], {
    cwd: appDir,
    env: {
      ...process.env,
      ASPNETCORE_ENVIRONMENT: 'Development',
      ASPNETCORE_URLS: baseURL,
      ASPNETCORE_WEBROOT: join(siteDir, 'browser'),
      PublicUrl: baseURL,
      ClientIpHeader: clientIpHeader,
      ConnectionStrings__SqliteConnection: `Data Source=${join(dataDir, 'test.db')}`,
      FileStorage__LocalRootPath: join(dataDir, 'uploads'),
      Jwt__SigningKey: 'e2e-only-signing-key-please-replace-me-1234567890',
      DATABASE_URL: off,
      FileStorage__ConnectionString: off,
      Registration__Code: off,
      ADMIN_API_KEY: off,
      Email__SmtpHost: off,
      Email__Password: off,
      Ai__Endpoint: off,
      Ai__ApiKey: off,
      Ai__Deployment: off,
      DocumentIntelligence__Endpoint: off,
      DocumentIntelligence__ApiKey: off,
      LocalOcr__Enabled: 'false',
      PriceWatch__AllowLocalAddresses: 'true',
    },
  });

  const log = createWriteStream(logFile);
  for (const output of [app.stdout, app.stderr]) {
    output.pipe(log, { end: false });
    output.pipe(process.stderr, { end: false });
  }
  app.on('exit', (code) => process.exit(code ?? 1));
}

main().catch((error) => {
  console.error(error);
  process.exit(1);
});

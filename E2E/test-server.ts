import { tmpdir } from 'node:os';
import { join } from 'node:path';

export const port = 5199;
export const baseURL = `http://localhost:${port}`;
export const dataDir = join(tmpdir(), 'mylife-admin-e2e');
export const logFile = join(dataDir, 'app.log');
export const clientIpHeader = 'X-E2E-Client-IP';

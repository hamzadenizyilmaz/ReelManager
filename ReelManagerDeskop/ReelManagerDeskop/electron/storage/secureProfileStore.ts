import { app, safeStorage } from 'electron';
import fs from 'node:fs';
import path from 'node:path';

function getStorePath(): string {
  return path.join(app.getPath('userData'), 'secure-profiles.json');
}

function readAll(): Record<string, string> {
  const file = getStorePath();
  if (!fs.existsSync(file)) return {};
  try {
    return JSON.parse(fs.readFileSync(file, 'utf8'));
  } catch {
    return {};
  }
}

function writeAll(data: Record<string, string>): void {
  fs.mkdirSync(path.dirname(getStorePath()), { recursive: true });
  fs.writeFileSync(getStorePath(), JSON.stringify(data, null, 2), { mode: 0o600 });
}

export function saveSecureCredential(key: string, secretValue: string): boolean {
  const profiles = readAll();
  profiles[key] = safeStorage.isEncryptionAvailable()
    ? safeStorage.encryptString(secretValue).toString('base64')
    : Buffer.from(secretValue, 'utf8').toString('base64');
  writeAll(profiles);
  return true;
}

export function loadSecureCredential(key: string): string | null {
  const raw = readAll()[key];
  if (!raw) return null;
  try {
    const buf = Buffer.from(raw, 'base64');
    return safeStorage.isEncryptionAvailable() ? safeStorage.decryptString(buf) : buf.toString('utf8');
  } catch {
    return null;
  }
}

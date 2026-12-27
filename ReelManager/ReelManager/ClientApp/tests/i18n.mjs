import { test } from 'node:test';
import assert from 'node:assert/strict';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';

const root = new URL('../src', import.meta.url).pathname.replace(/^\/([A-Z]:)/, '$1').replaceAll('%20', ' ');
const walk = dir => readdirSync(dir).flatMap(n => { const p = join(dir, n); return statSync(p).isDirectory() ? walk(p) : [p]; });
const files = walk(root).filter(p => /\.tsx?$/.test(p)).map(p => [p.slice(root.length + 1), readFileSync(p, 'utf8')]);
const tr = JSON.parse(readFileSync(join(root, 'locales/tr.json'), 'utf8'));
const seed = readFileSync(join(root, '../../DAL/Scripts/Install/005_SeedPermissions.sql'), 'utf8');

// Values the server sends that are shown through t(value).
export const serverValues = ['Active', 'Inactive', 'Archived', 'Depleted', 'Scrapped', 'Planned', 'InProgress', 'Completed', 'Cancelled', 'Ordered', 'PartiallyReceived', 'Received', 'Released', 'Consumed', 'Open', 'Superseded', 'Available', 'Partial', 'Missing', 'Unmatched', 'DNP',
  'Added', 'Removed', 'Changed', 'SMD', 'THT', 'Mechanical', 'DropIn', 'Functional', 'Similar', 'NRND', 'EOL', 'Obsolete', 'Compliant', 'web', 'desktop', 'cli', 'info', 'warning', 'critical', 'danger', 'Full', 'Scheduled', 'PreRestore', 'Manual', 'ProductionOrder', 'FEFO', 'FIFO', 'en', 'tr',
  'CREATED', 'TRANSFER', 'STATUS_ACTIVE', 'STATUS_QUARANTINE', 'STATUS_SCRAPPED', 'STATUS_ARCHIVED', 'STATUS_DEPLETED', 'MSL_OPEN', 'MSL_SEAL', 'MSL_BAKE',
  'LOGIN_SUCCESS', 'LOGIN_FAILED', 'LOGIN_FAILED_UNKNOWN_USER', 'ACCOUNT_LOCKED', 'MFA_FAILED', 'REFRESH_TOKEN_REUSE_DETECTED',
  'Runtime (.NET 10+)', 'Data Directory Writable', 'appsettings.json Writable', 'Keys Directory Writable', 'Available Disk Space', 'Database Engine',
  ...[...seed.matchAll(/\('[\w.]+', '\w+', '([^']+)'\)/g)].map(m => m[1])];

const used = new Set(serverValues);
for (const [, text] of files) for (const m of text.matchAll(/\b[tk]\(\s*(['"])((?:\\.|(?!\1).)*)\1/g)) used.add(m[2].replaceAll("\\'", "'").replaceAll('\\\\', '\\'));

if (process.argv.includes('--list')) { console.log(JSON.stringify([...used].filter(x => !(x in tr)))); process.exit(0); }

test('every text has a Turkish translation', () => assert.deepEqual([...used].filter(x => !tr[x]?.trim()), []));
test('codes from the server have an English name', () => {
  const en = JSON.parse(readFileSync(join(root, 'locales/en.json'), 'utf8'));
  assert.deepEqual([...used].filter(x => /^[A-Z][a-z]+([A-Z][a-z]+)+$|^[A-Z]+_|^CREATED$|^TRANSFER$/.test(x) && x !== 'ReelManager' && !en[x]), []);
  assert.deepEqual(Object.keys(en).filter(x => !(x in tr)), []);
});
test('the dictionary has no unused text', () => assert.deepEqual(Object.keys(tr).filter(x => !used.has(x)), []));
test('placeholders are identical', () => {
  const names = s => [...s.matchAll(/\{\{(\w+)\}\}/g)].map(m => m[1]).sort().join();
  assert.deepEqual(Object.entries(tr).filter(([en, text]) => names(en) !== names(text)), []);
});
test('no page contains untranslated text', () => {
  const found = [];
  for (const [name, source] of files) {
    if (!name.endsWith('.tsx')) continue;
    for (const m of source.matchAll(/>([^<>{}\n]*[A-Za-z]{3,}[^<>{}\n]*)<\/(?:p|h1|h2|h3|span|button|label|th|td|strong|a|li|dt|dd|legend|option)>/g)) {
      const text = m[1].trim();
      if (text && !/^(ReelManager|DNP|RM|=>|CSV)$|[=;()]|&&/.test(text)) found.push(name + ': ' + text);
    }
    for (const m of source.matchAll(/(?:aria-label|title|placeholder|alt)="([^"]*[A-Za-z]{3,}[^"]*)"/g)) if (!/^(https:|MES|SQLEXPRESS|ZPL)/.test(m[1])) found.push(name + ': ' + m[1]);
  }
  assert.deepEqual(found, []);
});

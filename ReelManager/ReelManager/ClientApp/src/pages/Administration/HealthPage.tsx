import { useState } from 'react';
import { Link } from 'react-router-dom';
import { api, describe, errorCatalog } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, k, useT } from '@/locales/i18n';
import { Badge, Card, DataTable, FormDialog, LoadingState, PageHeader } from '@/components/common/UI';

export default function HealthPage({ kind }: { kind: 'health' | 'updates' }) { return kind === 'health' ? <Health /> : <Updates />; }
interface Snapshot {
  version: string; runtime: string; os: string; architecture: string; uptimeSeconds: number; memoryBytes: number; diskFreeBytes: number; diskTotalBytes: number;
  schema: { databaseName?: string; serverVersion?: string; serverEdition?: string; appliedScriptCount: number; isInstalled: boolean }; pendingScripts: string[]; scriptProblem?: string;
  database: { databaseBytes: number; lastBackupAt?: string; failedWebhooks: number; pendingWebhooks: number; securityAlerts: number; lockedAccounts: number; activeSessions: number; unbalancedReels: number; ledgerMismatches: number; reservationMismatches: number };
  jobs: { name: string; lastRunUtc: string; lastSuccessUtc?: string; healthy: boolean }[]; recentErrors: { code: string; id?: string; count: number; lastSeen: string }[];
}
const JOBS: Record<string, string> = { cleanup: k('Cleanup'), reservations: k('Release expired reservations'), alerts: k('Stock alerts'), 'scheduled-backup': k('Daily backup'), webhooks: k('Webhook delivery') };

function Health() {
  const t = useT();
  const { user, can, pushToast } = useAppStore();
  const data = useLoad<Snapshot>('/api/system'), d = data.data;
  const [busy, setBusy] = useState(false);
  const [migrating, setMigrating] = useState(false);
  const maintain = async () => { setBusy(true); try { await api.post('/api/system/maintenance', undefined, 600_000); pushToast('success', t('Maintenance finished.')); await data.reload(); } catch (e) { pushToast('error', describe(e)); } finally { setBusy(false); } };
  if (!d) return data.error ? <Card><DataTable caption={t('System health')} rows={null} columns={[]} rowKey={() => 0} error={data.error} retry={data.reload} /></Card> : <LoadingState />;
  const db = d.database, age = db.lastBackupAt ? (Date.now() - new Date(db.lastBackupAt).getTime()) / 86400000 : Infinity, tr = document.documentElement.lang === 'tr';
  const mismatches = db.unbalancedReels + db.ledgerMismatches + db.reservationMismatches;
  const checks: [string, boolean, React.ReactNode][] = [
    [t('Database'), d.schema.isInstalled, `${d.schema.databaseName} · ${d.schema.serverEdition}`], [t('Database scripts'), !d.pendingScripts.length && !d.scriptProblem, d.scriptProblem ? t('Changed script: {{name}}', { name: d.scriptProblem }) : d.pendingScripts.length ? t('Pending: {{name}}', { name: d.pendingScripts.join(', ') }) : t('{{count}} applied', { count: d.schema.appliedScriptCount })],
    [t('Stock ledger'), mismatches === 0, mismatches === 0 ? t('Balances match movements and reservations') : t('{{count}} differences', { count: mismatches })], [t('Last backup'), age < 7, db.lastBackupAt ? format.time(db.lastBackupAt) : t('Never')],
    [t('Free disk space'), d.diskFreeBytes > Math.max(5e9, db.databaseBytes * 2), `${format.bytes(d.diskFreeBytes)} / ${format.bytes(d.diskTotalBytes)}`], [t('Webhooks'), db.failedWebhooks === 0, t('{{failed}} failed, {{pending}} waiting', { failed: db.failedWebhooks, pending: db.pendingWebhooks })],
    [t('Security warnings (24 h)'), db.securityAlerts === 0, t('{{alerts}} warnings, {{locked}} locked accounts', { alerts: db.securityAlerts, locked: db.lockedAccounts })]];
  const uptime = d.uptimeSeconds >= 86400 ? t('{{count}} days', { count: Math.floor(d.uptimeSeconds / 86400) }) : t('{{count}} minutes', { count: Math.floor(d.uptimeSeconds / 60) });
  return <div className="space-y-6">
    <PageHeader title={t('System health')} actions={<><button type="button" className="rm-btn rm-btn-secondary" disabled={data.loading} onClick={() => void data.reload()}>{t('Refresh')}</button>{can('settings.manage') && <button type="button" className="rm-btn rm-btn-secondary" disabled={busy} onClick={() => void maintain()}>{busy ? t('Working…') : t('Run maintenance')}</button>}{d.pendingScripts.length > 0 && user?.roles.includes('SuperAdmin') && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setMigrating(true)}>{t('Update database')}</button>}</>} />
    <Card><DataTable caption={t('System health')} rows={checks} rowKey={c => c[0]} columns={[{ label: t('Check'), value: c => <strong>{c[0]}</strong> }, { label: t('Status'), value: c => <Badge tone={c[1] ? 'success' : 'danger'}>{c[1] ? t('OK') : t('Check needed')}</Badge> }, { label: t('Details'), value: c => c[2] }]} /></Card>
    <div className="grid lg:grid-cols-2 gap-6">
      <Card title={t('Background tasks')}><DataTable caption={t('Background tasks')} rows={d.jobs} rowKey={j => j.name} empty={t('Tasks have not run since the start.')} columns={[{ label: t('Task'), value: j => t(JOBS[j.name] ?? j.name) }, { label: t('Last run'), value: j => format.time(j.lastRunUtc) }, { label: t('Status'), value: j => <Badge tone={j.healthy ? 'success' : 'danger'}>{j.healthy ? t('OK') : t('Failed')}</Badge> }]} /></Card>
      <Card title={t('Server')}><dl className="space-y-2 text-sm">{([[t('Version'), d.version], [t('Running for'), uptime], [t('Memory'), format.bytes(d.memoryBytes)], [t('Database size'), format.bytes(db.databaseBytes)], [t('Active sessions'), db.activeSessions], [t('Runtime'), d.runtime], [t('System'), `${d.os} ${d.architecture}`], ['SQL Server', d.schema.serverVersion], [t('License'), 'AGPL-3.0']] as [string, React.ReactNode][]).map(([label, value]) => <div key={label} className="flex justify-between gap-4"><dt style={{ color: 'var(--rm-muted)' }}>{label}</dt><dd className="font-semibold text-right break-words min-w-0">{value}</dd></div>)}</dl></Card>
    </div>
    <Card title={t('Errors of the last 24 hours')}><DataTable caption={t('Errors of the last 24 hours')} rows={d.recentErrors} rowKey={e => e.code} empty={t('No recorded errors.')} columns={[{ label: t('Code'), value: e => can('audit.view') ? <Link className="rm-link font-mono text-xs font-semibold" to={'/admin/audit?errorCode=' + e.code}>{e.id}</Link> : <span className="font-mono text-xs">{e.id}</span> }, { label: t('Count'), right: true, value: e => e.count }, { label: t('Last seen'), nowrap: true, value: e => format.time(e.lastSeen) }, { label: t('Cause'), value: e => errorCatalog[e.code]?.[tr ? 'causeTr' : 'causeEn'] }, { label: t('Solution'), value: e => errorCatalog[e.code]?.[tr ? 'tr' : 'en'] }]} /></Card>
    <FormDialog open={migrating} title={t('Update database')} submit={t('Apply scripts')} onClose={() => setMigrating(false)} onSubmit={async () => { await api.post('/api/system/migrations', undefined, 3_600_000); pushToast('success', t('Database updated.')); await data.reload(); }}><p>{d.pendingScripts.join(', ')}</p><p>{t('Create a backup first. Users are paused while the scripts run.')}</p></FormDialog>
  </div>;
}

function Updates() {
  const t = useT();
  const data = useLoad<{ enabled: boolean; currentVersion: string; latestVersion?: string; updateAvailable: boolean; releaseNotes?: string; releaseUrl?: string }>('/api/updates/check'), d = data.data;
  return <div className="space-y-6"><PageHeader title={t('Updates')} subtitle={t('This page only checks for new versions. They are installed on the server.')} actions={<button type="button" className="rm-btn rm-btn-secondary" disabled={data.loading} onClick={() => void data.reload()}>{t('Check again')}</button>} />
    <Card>{data.error ? <p role="alert">{describe(data.error)}</p> : !d ? <LoadingState /> : <div className="space-y-3 text-sm"><p>{t('Installed version')}: <strong>{d.currentVersion}</strong></p>{!d.enabled ? <p>{t('The update check is off. Turn it on under Settings.')}</p> : <><p>{t('Latest version')}: <strong>{d.latestVersion}</strong> <Badge tone={d.updateAvailable ? 'warning' : 'success'}>{d.updateAvailable ? t('Update available') : t('Up to date')}</Badge></p>{d.updateAvailable && d.releaseNotes && <pre className="rm-pre whitespace-pre-wrap">{d.releaseNotes}</pre>}{d.updateAvailable && d.releaseUrl?.startsWith('https://github.com/') && <a className="rm-link" href={d.releaseUrl} target="_blank" rel="noreferrer">{t('Open release page')}</a>}</>}</div>}</Card></div>;
}

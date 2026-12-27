import { useState } from 'react';
import { faDatabase } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe, InputError } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader } from '@/components/common/UI';

interface Backup { id: number; backupName: string; backupType: string; fileSizeBytes: number; sha256Checksum: string; createdAt: string }
export default function BackupPage() {
  const t = useT();
  const { user, setUser, pushToast } = useAppStore();
  const list = useLoad<Backup[]>('/api/backup');
  const [busy, setBusy] = useState<string | null>(null);
  const [restoring, setRestoring] = useState<Backup | null>(null);
  const [removing, setRemoving] = useState<Backup | null>(null);
  const run = async (id: string, work: () => Promise<string>) => { setBusy(id); try { pushToast('success', await work()); await list.reload(); } catch (e) { pushToast('error', describe(e)); } finally { setBusy(null); } };
  return <div className="space-y-6">
    <PageHeader title={t('Backup and restore')} subtitle={t('Backups are verified by SQL Server after creation. Set the daily schedule under Settings.')} actions={<button type="button" className="rm-btn rm-btn-primary" disabled={busy !== null} onClick={() => void run('new', async () => { await api.post('/api/backup', undefined, 3_600_000); return t('Backup created and verified.'); })}><Icon icon={faDatabase} /> {busy === 'new' ? t('Working…') : t('Create backup')}</button>} />
    <Card><DataTable caption={t('Backups')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={b => b.id} empty={t('No backup yet. Create one before the next update.')}
      columns={[{ label: t('Created'), nowrap: true, value: b => format.time(b.createdAt) }, { label: t('File'), value: b => <span className="font-mono text-xs break-all">{b.backupName}</span> }, { label: t('Type'), value: b => <Badge>{t(b.backupType)}</Badge> }, { label: t('Size'), right: true, value: b => b.fileSizeBytes ? format.bytes(b.fileSizeBytes) : t('On the SQL Server host') }, { label: 'SHA-256', value: b => <span className="font-mono text-xs" title={b.sha256Checksum}>{b.sha256Checksum.slice(0, 12)}…</span> }]}
      actions={b => <><Action disabled={busy !== null} onClick={() => void run('v' + b.id, async () => { const r = await api.post<{ sha256Verified: boolean }>(`/api/backup/${b.id}/verify`, undefined, 3_600_000); return r.sha256Verified ? t('Backup set and file hash are intact.') : t('Backup set is intact. The file is on another host, so its hash was not checked.'); })}>{busy === 'v' + b.id ? t('Working…') : t('Verify')}</Action>
        <a className="rm-btn rm-btn-secondary rm-btn-small" href={`/api/backup/${b.id}/download`}>{t('Download')}</a>
        {user?.roles.includes('SuperAdmin') && <Action onClick={() => setRestoring(b)}>{t('Restore')}</Action>}<Action danger onClick={() => setRemoving(b)}>{t('Delete')}</Action></>} /></Card>
    <FormDialog open={removing !== null} title={t('Delete this backup?')} submit={t('Delete')} danger onClose={() => setRemoving(null)} onSubmit={async () => { await api.delete('/api/backup/' + removing!.id); pushToast('success', t('Deleted.')); await list.reload(); }}><p className="break-all">{removing?.backupName}</p><p>{t('The file is deleted permanently.')}</p></FormDialog>
    <FormDialog open={restoring !== null} title={t('Restore database')} submit={t('Replace database')} danger onClose={() => setRestoring(null)} fields={[{ name: 'confirmation', label: t('Type {{text}}', { text: `RESTORE-${restoring?.id}` }), required: true, mono: true }, { name: 'password', label: t('Your password'), type: 'password', required: true, autoComplete: 'current-password' }]}
      onSubmit={async v => { if (v.confirmation !== `RESTORE-${restoring!.id}`) throw new InputError(t('The confirmation text does not match.')); const r = await api.restore(restoring!.id, v.password); pushToast('success', t('Database restored. Safety copy: {{name}}', { name: r.preRestoreSafetyBackup })); setUser(null); }}>
      <p className="break-all font-mono text-xs">{restoring?.backupName}</p><p>{t('Everything saved after this backup is lost. A safety copy is taken first. All users are signed out and API keys are disabled. Stop other application instances before you continue.')}</p></FormDialog>
  </div>;
}

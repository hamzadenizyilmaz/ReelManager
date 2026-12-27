import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader } from '@/components/common/UI';

interface Role { id: number; name: string; isSystem: boolean; userCount: number; codes: string | null }
export default function RolesPage() {
  const t = useT();
  const { user, pushToast } = useAppStore();
  const root = !!user?.roles.includes('SuperAdmin');
  const list = useLoad<Role[]>('/api/roles');
  const permissions = useLoad<{ code: string; module: string; description: string }[]>('/api/permissions').data ?? [];
  const [editing, setEditing] = useState<Role | null>(null);
  const [removing, setRemoving] = useState<Role | null>(null);
  const codes = (r: Role | null) => r?.codes?.split(',') ?? [], locked = !root || !!editing?.isSystem;
  return <div className="space-y-6">
    <PageHeader title={t('Roles and permissions')} subtitle={t('Built-in roles are fixed. Create your own role for other combinations.')} actions={root && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setEditing({ id: 0, name: '', isSystem: false, userCount: 0, codes: null })}><Icon icon={faPlus} /> {t('New role')}</button>} />
    <Card><DataTable caption={t('Roles and permissions')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.id} columns={[{ label: t('Role'), value: r => <span className="font-semibold">{r.name} {r.isSystem && <Badge>{t('Built in')}</Badge>}</span> }, { label: t('Users'), right: true, value: r => r.userCount }, { label: t('Permissions'), right: true, value: r => codes(r).length }]}
      actions={r => <><Action onClick={() => setEditing(r)}>{r.isSystem || !root ? t('View') : t('Edit')}</Action>{root && !r.isSystem && <Action danger onClick={() => setRemoving(r)}>{t('Delete')}</Action>}</>} /></Card>
    <FormDialog open={editing !== null} title={editing?.name || t('New role')} submit={t('Save role')} disabled={locked} maxWidth="max-w-3xl" onClose={() => setEditing(null)} initial={{ name: editing?.name ?? '', permissions: codes(editing) }}
      fields={[{ name: 'name', label: t('Role name'), required: true, maxLength: 80, disabled: !!editing?.id, wide: true }, { name: 'permissions', label: t('Permissions'), type: 'checklist', disabled: locked, options: permissions.map(p => ({ value: p.code, label: t(p.description), hint: p.code })) }]}
      onSubmit={async v => { const body = { ...v, previousPermissions: codes(editing) }; if (editing!.id) await api.put('/api/roles/' + editing!.id, body); else await api.post('/api/roles', body); pushToast('success', t('Saved.')); await list.reload(); }}>
      {(editing?.userCount ?? 0) > 0 && !locked && <p className="rm-note">{t('Saving signs out {{count}} users and disables their API keys.', { count: editing?.userCount })}</p>}
    </FormDialog>
    <FormDialog open={removing !== null} title={t('Delete {{name}}?', { name: removing?.name ?? '' })} submit={t('Delete')} danger onClose={() => setRemoving(null)} onSubmit={async () => { await api.delete('/api/roles/' + removing!.id); pushToast('success', t('Deleted.')); await list.reload(); }}><p>{t('Only roles without users can be deleted.')}</p></FormDialog>
  </div>;
}

import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader } from '@/components/common/UI';

export default function AccessPage({ kind }: { kind: 'sessions' | 'api-keys' }) { return kind === 'sessions' ? <Sessions /> : <Keys />; }

interface Session { id: number; userId: number; username: string; clientType: string; deviceName?: string; ipAddress?: string; createdAt: string; lastActivityAt: string; expiresAt: string }
function Sessions() {
  const t = useT();
  const { user, pushToast } = useAppStore();
  const list = useLoad<Session[]>('/api/users/sessions');
  const [ending, setEnding] = useState<Session | null>(null);
  return <div className="space-y-6"><PageHeader title={t('Sessions')} />
    <Card><DataTable caption={t('Sessions')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={s => s.id} columns={[{ label: t('User'), value: s => <strong>{s.username}</strong> }, { label: t('Client'), value: s => `${t(s.clientType)}${s.deviceName ? ' · ' + s.deviceName : ''}` }, { label: t('Address'), mono: true, value: s => s.ipAddress }, { label: t('Signed in'), value: s => format.time(s.createdAt) }, { label: t('Last renewed'), value: s => format.time(s.lastActivityAt) }, { label: t('Expires'), value: s => format.time(s.expiresAt) }]}
      actions={s => s.userId !== user?.id && <Action onClick={() => setEnding(s)}>{t('End sessions')}</Action>} /></Card>
    <FormDialog open={ending !== null} title={t('End sessions of {{name}}?', { name: ending?.username ?? '' })} submit={t('End sessions')} onClose={() => setEnding(null)} onSubmit={async () => { await api.delete(`/api/users/${ending!.userId}/sessions`); pushToast('success', t('Sessions ended.')); await list.reload(); }}><p>{t('The user must sign in again on every device.')}</p></FormDialog></div>;
}

interface Key { id: number; name: string; keyPrefix: string; scopesJson: string; isActive: boolean; expiresAt?: string; lastUsedAt?: string; createdAt: string; username: string }
function Keys() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<Key[]>('/api/api-keys');
  const permissions = useLoad<{ code: string; description: string }[]>(can('roles.manage') ? '/api/permissions' : null).data;
  const mine = useAppStore(s => s.user?.permissions) ?? [];
  const [creating, setCreating] = useState(false);
  const [secret, setSecret] = useState<string | null>(null);
  const [revoking, setRevoking] = useState<Key | null>(null);
  const scopes = (permissions ?? mine.map(code => ({ code, description: code }))).filter(p => can(p.code));
  return <div className="space-y-6">
    <PageHeader title={t('API keys')} subtitle={t('Keys act with the selected permissions only. They cannot manage users or settings of the account.')} actions={<button type="button" className="rm-btn rm-btn-primary" onClick={() => setCreating(true)}><Icon icon={faPlus} /> {t('New API key')}</button>} />
    {secret && <Card title={t('New API key')}><p className="text-sm mb-2">{t('Copy it now. It is not shown again.')}</p><code className="rm-pre block break-all" data-secret>{secret}</code><div className="mt-3"><Action onClick={() => setSecret(null)}>{t('I have stored it')}</Action></div></Card>}
    <Card><DataTable caption={t('API keys')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.id}
      columns={[{ label: t('Name'), value: r => <strong>{r.name}</strong> }, { label: t('Starts with'), mono: true, value: r => r.keyPrefix + '…' }, { label: t('Owner'), value: r => r.username }, { label: t('Permissions'), value: r => <span className="text-xs">{(JSON.parse(r.scopesJson) as string[]).join(', ')}</span> }, { label: t('Expires'), value: r => r.expiresAt ? format.time(r.expiresAt) : t('Never') }, { label: t('Last used'), value: r => r.lastUsedAt && format.time(r.lastUsedAt) }, { label: t('Status'), value: r => { const ok = r.isActive && (!r.expiresAt || new Date(r.expiresAt) > new Date()); return <Badge tone={ok ? 'success' : 'neutral'}>{ok ? t('Active') : r.isActive ? t('Expired') : t('Revoked')}</Badge>; } }]}
      actions={r => r.isActive && <Action danger onClick={() => setRevoking(r)}>{t('Revoke')}</Action>} /></Card>
    <FormDialog open={creating} title={t('New API key')} submit={t('Create key')} maxWidth="max-w-3xl" onClose={() => setCreating(false)} initial={{ scopes: [] }} fields={[{ name: 'name', label: t('Name'), required: true, placeholder: 'MES' }, { name: 'expiresAt', label: t('Expires'), type: 'datetime-local' }, { name: 'scopes', label: t('Permissions'), type: 'checklist', options: scopes.map(p => ({ value: p.code, label: t(p.description), hint: p.code })) }]}
      onSubmit={async v => { const r = await api.post<{ apiKey: string }>('/api/api-keys', v); setSecret(r.apiKey); await list.reload(); }} />
    <FormDialog open={revoking !== null} title={t('Revoke {{name}}?', { name: revoking?.name ?? '' })} submit={t('Revoke')} danger onClose={() => setRevoking(null)} onSubmit={async () => { await api.delete('/api/api-keys/' + revoking!.id); setSecret(null); pushToast('success', t('Key revoked.')); await list.reload(); }}><p>{t('Clients using this key lose access at once. This cannot be undone.')}</p></FormDialog>
  </div>;
}

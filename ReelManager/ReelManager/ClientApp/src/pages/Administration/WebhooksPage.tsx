import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe, query } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader } from '@/components/common/UI';

interface Hook { id: number; name: string; url: string; eventsJson: string; isActive: boolean; isSigned: boolean; failedCount: number; pendingCount: number }
interface Delivery { id: number; webhookName: string; eventType: string; responseStatus?: number; responseBody?: string; attemptCount: number; succeeded: boolean; createdAt?: string; lastAttemptAt: string; nextAttemptAt?: string }
export default function WebhooksPage() {
  const t = useT();
  const pushToast = useAppStore(s => s.pushToast);
  const list = useLoad<Hook[]>('/api/webhooks');
  const events = useLoad<string[]>('/api/webhooks/events').data ?? [];
  const [failedOnly, setFailedOnly] = useState(false);
  const deliveries = useLoad<Delivery[]>('/api/webhooks/deliveries' + query({ failedOnly }));
  const [editing, setEditing] = useState<Hook | 'new' | null>(null);
  const [removing, setRemoving] = useState<Hook | null>(null);
  const [secret, setSecret] = useState<string | null>(null);
  const row = editing === 'new' ? null : editing;
  const test = async (hook: Hook) => { try { await api.post(`/api/webhooks/${hook.id}/test`); pushToast('success', t('Test event queued.')); setTimeout(() => void deliveries.reload(), 4000); } catch (e) { pushToast('error', describe(e)); } };
  return <div className="space-y-6">
    <PageHeader title={t('Webhooks')} subtitle={t('Signed events for other systems. Failed deliveries are repeated four times.')} actions={<button type="button" className="rm-btn rm-btn-primary" onClick={() => setEditing('new')}><Icon icon={faPlus} /> {t('New webhook')}</button>} />
    {secret && <Card title={t('Signing secret')}><p className="text-sm mb-2">{t('Copy it now. It is not shown again.')}</p><code className="rm-pre block break-all">{secret}</code><div className="mt-3"><Action onClick={() => setSecret(null)}>{t('I have stored it')}</Action></div></Card>}
    <Card><DataTable caption={t('Webhooks')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={h => h.id}
      columns={[{ label: t('Name'), value: h => <strong>{h.name}</strong> }, { label: t('Address'), value: h => <span className="break-all">{h.url}</span> }, { label: t('Events'), value: h => <span className="text-xs">{(JSON.parse(h.eventsJson) as string[]).join(', ')}</span> }, { label: t('Pending'), right: true, value: h => h.pendingCount }, { label: t('Failed'), right: true, value: h => h.failedCount }, { label: t('Status'), value: h => <Badge tone={h.isActive ? 'success' : 'neutral'}>{h.isActive ? t('Active') : t('Paused')}</Badge> }]}
      actions={h => <><Action onClick={() => void test(h)}>{t('Send test')}</Action><Action onClick={() => setEditing(h)}>{t('Edit')}</Action><Action danger onClick={() => setRemoving(h)}>{t('Delete')}</Action></>} /></Card>
    <Card title={t('Deliveries')} actions={<><label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={failedOnly} onChange={e => setFailedOnly(e.target.checked)} />{t('Failed only')}</label><Action onClick={() => void deliveries.reload()}>{t('Refresh')}</Action></>}>
      <DataTable caption={t('Deliveries')} rows={deliveries.data} loading={deliveries.loading} error={deliveries.error} retry={deliveries.reload} rowKey={d => d.id} empty={t('No deliveries yet.')}
        columns={[{ label: t('Time'), nowrap: true, value: d => format.time(d.createdAt ?? d.lastAttemptAt) }, { label: t('Webhook'), value: d => d.webhookName }, { label: t('Event'), mono: true, value: d => d.eventType }, { label: t('Attempts'), right: true, value: d => d.attemptCount }, { label: t('Answer'), value: d => <span className="break-all text-xs">{d.responseStatus ?? ''} {d.responseBody?.slice(0, 120)}</span> }, { label: t('Status'), value: d => <Badge tone={d.succeeded ? 'success' : d.nextAttemptAt ? 'warning' : 'danger'}>{d.succeeded ? t('Delivered') : d.nextAttemptAt ? t('Waiting') : t('Failed')}</Badge> }]} /></Card>
    <FormDialog open={editing !== null} title={row ? t('Edit {{name}}', { name: row.name }) : t('New webhook')} submit={t('Save')} maxWidth="max-w-2xl" onClose={() => setEditing(null)} initial={row ? { ...row, events: JSON.parse(row.eventsJson) } : { isActive: true, events: [] }}
      fields={[{ name: 'name', label: t('Name'), required: true }, { name: 'isActive', label: t('Active'), type: 'checkbox' }, { name: 'url', label: t('Address'), type: 'url', required: true, wide: true, maxLength: 2000, placeholder: 'https://' }, { name: 'events', label: t('Events'), type: 'checklist', options: events.map(e => ({ value: e, label: e })) }]}
      onSubmit={async v => { if (row) await api.put('/api/webhooks/' + row.id, v); else setSecret((await api.post<{ signingSecret: string }>('/api/webhooks', v)).signingSecret); pushToast('success', t('Saved.')); await list.reload(); }} />
    <FormDialog open={removing !== null} title={t('Delete {{name}}?', { name: removing?.name ?? '' })} submit={t('Delete')} danger onClose={() => setRemoving(null)} onSubmit={async () => { await api.delete('/api/webhooks/' + removing!.id); pushToast('success', t('Deleted.')); await list.reload(); await deliveries.reload(); }}><p>{t('Waiting deliveries and the delivery history are deleted too.')}</p></FormDialog>
  </div>;
}

import { useState } from 'react';
import { api } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader } from '@/components/common/UI';

interface Provider { id: number; code: string; name: string; baseUrl?: string; priority: number; rateLimitPerMinute: number; cacheTtlMinutes: number; isEnabled: boolean }
export default function IntegrationsPage() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<Provider[]>('/api/integrations');
  const [editing, setEditing] = useState<Provider | null>(null);
  return <div className="space-y-6">
    <PageHeader title={t('Integrations')} subtitle={t('This version searches local data only. The settings prepare later distributor connections.')} />
    <Card><DataTable caption={t('Integrations')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={p => p.id}
      columns={[{ label: t('Provider'), value: p => <span className="font-medium">{p.name}</span> }, { label: t('Address'), value: p => p.baseUrl || t('Local database') }, { label: t('Priority'), right: true, value: p => p.priority }, { label: t('Requests per minute'), right: true, value: p => p.rateLimitPerMinute }, { label: t('Cache (minutes)'), right: true, value: p => p.cacheTtlMinutes }, { label: t('Status'), value: p => <Badge tone={p.isEnabled ? 'success' : 'neutral'}>{p.isEnabled ? t('Active') : t('Not connected')}</Badge> }]}
      actions={can('integrations.manage') ? p => <Action onClick={() => setEditing(p)}>{t('Edit')}</Action> : undefined} /></Card>
    <FormDialog open={editing !== null} title={t('Edit {{name}}', { name: editing?.name ?? '' })} submit={t('Save')} initial={editing ?? undefined} onClose={() => setEditing(null)}
      fields={[{ name: 'priority', label: t('Priority'), type: 'number', min: 1, max: 1000, required: true }, { name: 'rateLimitPerMinute', label: t('Requests per minute'), type: 'number', min: 1, max: 10000, required: true }, { name: 'cacheTtlMinutes', label: t('Cache (minutes)'), type: 'number', min: 0, max: 43200, required: true }]}
      onSubmit={async v => { await api.put('/api/integrations/' + editing!.id, v); pushToast('success', t('Saved.')); await list.reload(); }} />
  </div>;
}

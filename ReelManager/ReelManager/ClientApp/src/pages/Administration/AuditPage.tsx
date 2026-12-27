import { useEffect, useState } from 'react';
import { api, describe, errorCatalog, query } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Badge, Card, DataTable, PageHeader } from '@/components/common/UI';

interface Entry { id: number; createdAt: string; username?: string; method: string; path: string; entityType: string; statusCode: number; errorCode?: string; errorId?: string; ipAddress?: string; correlationId?: string }
interface Event { id: number; createdAt: string; username?: string; eventType: string; severity: string; ipAddress?: string }
const empty = { user: '', module: '', errorCode: '', from: '', to: '', failedOnly: false };
export default function AuditPage() {
  const t = useT();
  const pushToast = useAppStore(s => s.pushToast);
  const start = new URLSearchParams(window.location.search).get('errorCode') ?? '';
  const [draft, setDraft] = useState({ ...empty, errorCode: start });
  const [filter, setFilter] = useState(draft);
  const params = { ...filter, from: filter.from && new Date(filter.from).toISOString(), to: filter.to && new Date(filter.to).toISOString(), limit: 100 };
  const list = useLoad<Entry[]>('/api/audit' + query(params));
  const events = useLoad<Event[]>('/api/audit/security');
  const [older, setOlder] = useState<Entry[]>([]);
  const [end, setEnd] = useState(false);
  useEffect(() => { setOlder([]); setEnd(false); }, [list.data]);
  const rows = list.data && [...list.data, ...older], tr = document.documentElement.lang === 'tr';
  const more = async () => { try { const next = await api.get<Entry[]>('/api/audit' + query({ ...params, beforeId: rows!.at(-1)!.id })); setOlder(o => [...o, ...next]); setEnd(next.length < 100); } catch (e) { pushToast('error', describe(e)); } };
  const input = (name: 'user' | 'module' | 'from' | 'to', label: string, type = 'text') => <label><span className="rm-label">{label}</span><input className="rm-input" type={type} value={draft[name]} onChange={e => setDraft(d => ({ ...d, [name]: e.target.value }))} /></label>;
  return <div className="space-y-6">
    <PageHeader title={t('Audit log')} />
    <Card>
      <form className="grid grid-cols-2 lg:grid-cols-6 gap-3 items-end mb-4" onSubmit={e => { e.preventDefault(); setFilter(draft); }}>
        {input('user', t('Username'))}{input('module', t('Module'))}
        <label><span className="rm-label">{t('Error code')}</span><select className="rm-input" value={draft.errorCode} onChange={e => setDraft(d => ({ ...d, errorCode: e.target.value }))}><option value="">{t('All')}</option>{Object.entries(errorCatalog).map(([code, e]) => <option key={code} value={code}>{e.id} {code}</option>)}</select></label>
        {input('from', t('From'), 'datetime-local')}{input('to', t('To'), 'datetime-local')}
        <div className="space-y-2"><label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={draft.failedOnly} onChange={e => setDraft(d => ({ ...d, failedOnly: e.target.checked }))} />{t('Failed only')}</label><button type="submit" className="rm-btn rm-btn-primary w-full">{t('Filter')}</button></div>
      </form>
      <DataTable caption={t('Audit log')} rows={rows} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.id} onMore={!end && (rows?.length ?? 0) >= 100 ? () => void more() : undefined}
        columns={[{ label: t('Time'), nowrap: true, value: r => format.time(r.createdAt) }, { label: t('User'), value: r => r.username ?? t('Anonymous') }, { label: t('Operation'), value: r => <span className="font-mono text-xs break-all">{r.method} {r.path}</span> }, { label: t('Result'), value: r => <Badge tone={r.statusCode < 400 ? 'success' : r.statusCode < 500 ? 'warning' : 'danger'}>{r.statusCode}</Badge> },
          { label: t('Error'), value: r => r.errorCode && <span className="text-xs"><strong className="font-mono">{r.errorId}</strong><span className="block">{errorCatalog[r.errorCode]?.[tr ? 'tr' : 'en']}</span></span> }, { label: t('Address'), mono: true, value: r => r.ipAddress }, { label: t('Trace number'), mono: true, value: r => <span className="break-all">{r.correlationId}</span> }]} />
    </Card>
    <Card title={t('Security events')}><DataTable caption={t('Security events')} rows={events.data} loading={events.loading} error={events.error} retry={events.reload} rowKey={r => r.id} columns={[{ label: t('Time'), nowrap: true, value: r => format.time(r.createdAt) }, { label: t('User'), value: r => r.username ?? t('Unknown') }, { label: t('Event'), value: r => t(r.eventType) }, { label: t('Address'), mono: true, value: r => r.ipAddress }, { label: t('Severity'), value: r => <Badge tone={r.severity === 'critical' ? 'danger' : r.severity === 'warning' ? 'warning' : 'neutral'}>{t(r.severity)}</Badge> }]} /></Card>
  </div>;
}

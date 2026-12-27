import { useNavigate } from 'react-router-dom';
import { api, describe } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, PageHeader } from '@/components/common/UI';

export default function InboxPage({ kind }: { kind: 'notifications' | 'activity' }) { return kind === 'notifications' ? <Notifications /> : <Activity />; }
interface Notice { id: number; notificationType: string; severity: string; title: string; message: string; quantity?: number; linkUrl?: string; isRead: boolean; createdAt: string }
function Notifications() {
  const t = useT();
  const navigate = useNavigate();
  const pushToast = useAppStore(s => s.pushToast);
  const list = useLoad<Notice[]>('/api/notifications', true), reload = list.reload;
  const text = (n: Notice) => n.notificationType === 'LowStock' ? t('{{count}} components are at or below their minimum stock.', { count: format.number(n.quantity) }) : n.notificationType === 'Expiring' ? t('{{count}} reels expire soon or have expired.', { count: format.number(n.quantity) }) : `${n.title}: ${n.message}`;
  const read = async (items: Notice[]) => { try { for (const n of items) await api.post(`/api/notifications/${n.id}/read`); window.dispatchEvent(new CustomEvent('rm:changed')); } catch (e) { pushToast('error', describe(e)); } };
  const unread = list.data?.filter(n => !n.isRead) ?? [];
  return <div className="space-y-6"><PageHeader title={t('Notifications')} actions={unread.length > 1 && <button type="button" className="rm-btn rm-btn-secondary" onClick={() => void read(unread)}>{t('Mark all as read')}</button>} />
    <Card><DataTable caption={t('Notifications')} rows={list.data} loading={list.loading && !list.data} error={list.error} retry={reload} rowKey={n => n.id} empty={t('Nothing new.')} columns={[{ label: t('Time'), nowrap: true, value: n => format.time(n.createdAt) }, { label: t('Message'), value: n => <span className={n.isRead ? '' : 'font-semibold'}>{text(n)}</span> }, { label: t('Severity'), value: n => <Badge tone={n.severity === 'danger' ? 'danger' : n.severity === 'warning' ? 'warning' : 'neutral'}>{t(n.severity)}</Badge> }]}
      actions={n => <>{n.linkUrl?.startsWith('/') && <Action onClick={() => { if (!n.isRead) void read([n]); navigate(n.linkUrl!); }}>{t('View')}</Action>}{!n.isRead && <Action onClick={() => void read([n])}>{t('Mark as read')}</Action>}</>} /></Card></div>;
}
interface Operation { id: number; username?: string; method: string; path: string; entityType: string; statusCode: number; createdAt: string }
function Activity() {
  const t = useT();
  const can = useAppStore(s => s.can);
  const list = useLoad<Operation[]>('/api/dashboard/activity?limit=100');
  return <div className="space-y-6"><PageHeader title={t('Recent activity')} subtitle={can('audit.view') ? t('Operations of all users.') : t('Your own operations.')} />
    <Card><DataTable caption={t('Recent activity')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.id} columns={[{ label: t('Time'), nowrap: true, value: r => format.time(r.createdAt) }, { label: t('User'), value: r => r.username ?? t('Anonymous') }, { label: t('Operation'), mono: true, value: r => `${r.method} ${r.path}` }, { label: t('Result'), value: r => <Badge tone={r.statusCode < 400 ? 'success' : 'warning'}>{r.statusCode < 400 ? t('OK') : t('Rejected ({{code}})', { code: r.statusCode })}</Badge> }]} /></Card></div>;
}

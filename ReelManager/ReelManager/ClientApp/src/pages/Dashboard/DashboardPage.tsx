import { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { faAngleRight } from '@fortawesome/free-solid-svg-icons';
import { query } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Icon } from '@/components/common/Icon';
import { Badge, Card, DataTable, EmptyState, Filter, LoadingState, PageHeader } from '@/components/common/UI';

interface Share { label: string; labelTr?: string; count: number; quantity: number }
interface Stats {
  totalComponents: number; totalInventoryQuantity: number; activeReels: number; availableStock: number; reservedStock: number; lowStockComponents: number; expiringStock: number; moistureAlerts: number;
  inventoryValues: { currency: string; amount: number }[]; activeProjects: number; activeProductionOrders: number; pendingPurchaseOrders: number; warehouseDistribution: Share[]; categoryDistribution: Share[];
  monthlyStockMovements: { month: string; stockIn: number; stockOut: number }[]; recentMovements: { id: number; movementNumber: string; movementType: string; componentName: string; mpn: string; quantity: number; warehouseName: string; createdAt: string }[];
}

export default function DashboardPage() {
  const t = useT();
  const navigate = useNavigate();
  const can = useAppStore(s => s.can);
  const [warehouseId, setWarehouseId] = useState('');
  const warehouses = useLoad<{ id: number; name: string }[]>(can('inventory.view') ? '/api/warehouses' : null).data ?? [];
  const stats = useLoad<Stats>('/api/dashboard/statistics' + query({ warehouseId }), true), s = stats.data;
  if (stats.error) return <div className="space-y-6"><PageHeader title={t('Dashboard')} /><Card><DataTable caption={t('Dashboard')} rows={null} columns={[]} rowKey={() => 0} error={stats.error} retry={stats.reload} /></Card></div>;
  if (!s) return <LoadingState />;
  const go = (path: string, permission: string) => can(permission) ? () => navigate(path) : undefined;
  const figures: [string, string, string | undefined, (() => void) | undefined][] = [
    [t('Components'), format.number(s.totalComponents), undefined, go('/components', 'components.view')],
    [t('Active reels'), format.number(s.activeReels), t('{{count}} pieces', { count: format.number(s.totalInventoryQuantity) }), go('/reels', 'reels.view')],
    [t('Free stock'), format.number(s.availableStock), t('{{count}} reserved', { count: format.number(s.reservedStock) }), go('/inventory', 'inventory.view')],
    [t('Stock value'), s.inventoryValues.map(v => format.money(v.amount, v.currency)).join(' · ') || format.money(0), undefined, go('/reports', 'reports.view')],
    [t('Open production orders'), format.number(s.activeProductionOrders), t('{{count}} active projects', { count: s.activeProjects }), go('/production', 'production.view')],
    [t('Open purchase orders'), format.number(s.pendingPurchaseOrders), undefined, go('/purchase-orders', 'procurement.view')]];
  const alerts = ([[s.lowStockComponents, t('Components at or below minimum stock'), go('/inventory/low-stock', 'inventory.view')], [s.expiringStock, t('Reels expired or expiring soon'), go('/inventory/expiring', 'reels.view')],
    [s.moistureAlerts, t('Open reels near the end of their floor life'), go('/inventory/moisture', 'reels.view')]] as [number, string, (() => void) | undefined][]).filter(([n]) => n > 0);
  return <div className="space-y-4">
    <PageHeader title={t('Dashboard')} actions={<><Filter label={t('Warehouse')} value={warehouseId} onChange={setWarehouseId} options={warehouses.map(w => ({ value: w.id, label: w.name }))} /><button type="button" className="rm-btn rm-btn-secondary" disabled={stats.loading} onClick={() => void stats.reload()}>{t('Refresh')}</button></>} />
    <div className="rm-card overflow-hidden">
      <div className="grid grid-cols-2 lg:grid-cols-3 2xl:grid-cols-6 gap-px" style={{ background: 'var(--rm-line)' }}>{figures.map(([label, value, detail, open]) => {
        const body = <><span className="block text-[0.8125rem]" style={{ color: 'var(--rm-muted)' }}>{label}</span><span className="block text-xl font-semibold tabular-nums break-words">{value}</span>
          <span className="block text-xs min-h-4" style={{ color: 'var(--rm-muted)' }}>{detail}</span></>;
        return open ? <button key={label} type="button" onClick={open} className="px-4 py-3 text-left cursor-pointer rm-figure">{body}</button> : <div key={label} className="px-4 py-3 rm-figure">{body}</div>;
      })}</div>
    </div>
    {alerts.length > 0 && <Card title={t('Needs attention')}><ul className="-my-1">{alerts.map(([n, text, open]) => <li key={text}>{open
      ? <button type="button" onClick={open} className="w-full flex items-center gap-3 py-1.5 text-left text-sm cursor-pointer hover:underline"><strong className="w-6 tabular-nums">{format.number(n)}</strong><span className="flex-1">{text}</span><Icon icon={faAngleRight} color="var(--rm-muted)" /></button>
      : <span className="flex items-center gap-3 py-1.5 text-sm"><strong className="w-6 tabular-nums">{format.number(n)}</strong>{text}</span>}</li>)}</ul></Card>}
    <div className="grid grid-cols-1 xl:grid-cols-3 gap-4">
      <Card title={t('Stock in and out by month')}>{s.monthlyStockMovements.length === 0 ? <EmptyState title={t('No movements yet.')} /> : <div className="space-y-4">{s.monthlyStockMovements.map(m => { const max = Math.max(1, ...s.monthlyStockMovements.flatMap(x => [x.stockIn, x.stockOut])); return <div key={m.month} className="text-sm"><div className="font-semibold mb-1">{m.month}</div>{([[t('In'), m.stockIn, 'var(--rm-primary)'], [t('Out'), m.stockOut, 'var(--rm-badge-warn-fg)']] as const).map(([name, value, color]) => <div key={name} className="flex items-center gap-2"><span className="w-12 text-xs">{name}</span><Bar share={value / max} color={color} /><span className="w-20 text-right tabular-nums text-xs">{format.number(value)}</span></div>)}</div>; })}</div>}</Card>
      <Distribution title={t('Stock by warehouse')} rows={s.warehouseDistribution} value={r => r.quantity} text={r => t('{{reels}} reels · {{count}} pieces', { reels: format.number(r.count), count: format.number(r.quantity) })} />
      <Distribution title={t('Components by category')} rows={s.categoryDistribution} value={r => r.count} text={r => t('{{parts}} parts · {{count}} pieces', { parts: format.number(r.count), count: format.number(r.quantity) })} />
    </div>
    <Card title={t('Latest movements')}><DataTable caption={t('Latest movements')} rows={s.recentMovements} rowKey={m => m.id} empty={t('No movements yet.')} columns={[{ label: t('Time'), nowrap: true, value: m => format.time(m.createdAt) }, { label: t('Type'), value: m => <Badge tone={m.quantity >= 0 ? 'success' : 'warning'}>{t(m.movementType)}</Badge> }, { label: t('Part number'), mono: true, value: m => m.mpn }, { label: t('Component'), value: m => m.componentName }, { label: t('Warehouse'), value: m => m.warehouseName }, { label: t('Change'), right: true, value: m => <strong>{m.quantity > 0 ? '+' : ''}{format.number(m.quantity)}</strong> }]} /></Card>
  </div>;
}

function Bar({ share, color }: { share: number; color: string }) {
  return <span className="flex-1 h-2" aria-hidden="true" style={{ background: 'var(--rm-hover)' }}><span className="block h-full" style={{ width: `${Math.round(share * 100)}%`, background: color }} /></span>;
}
function Distribution({ title, rows, value, text }: { title: string; rows: Share[]; value: (r: Share) => number; text: (r: Share) => string }) {
  const t = useT(), max = Math.max(1, ...rows.map(value));
  return <Card title={title}>{rows.length === 0 ? <EmptyState title={t('No records found.')} /> : <ul className="space-y-3">{rows.map(r => <li key={r.label}><div className="flex justify-between gap-3 text-sm mb-1"><span className="font-medium">{(document.documentElement.lang === 'tr' && r.labelTr) || r.label}</span><span className="text-xs tabular-nums text-right" style={{ color: 'var(--rm-muted)' }}>{text(r)}</span></div><span className="flex"><Bar share={value(r) / max} color="var(--rm-focus)" /></span></li>)}</ul>}</Card>;
}

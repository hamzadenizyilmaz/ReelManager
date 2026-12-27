import { useEffect, useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe, query } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, k, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, Filter, FormDialog, PageHeader } from '@/components/common/UI';

interface Movement { id: number; movementNumber: string; movementType: string; componentName: string; mpn: string; reelCode?: string; warehouseName: string; quantity: number; quantityBefore: number; quantityAfter: number; reason?: string; createdAt: string; performedByUsername?: string }
interface Reservation { id: number; reservationCode: string; componentName: string; mpn: string; reelCode?: string; warehouseName: string; quantity: number; releasedQuantity: number; consumedQuantity: number; referenceType: string; referenceId: number; status: string; expiresAt?: string; createdAt: string }
interface Warehouse { id: number; name: string; isActive: boolean; isDefault: boolean }
const TYPES = [k('IN'), k('OUT'), k('ADJUST'), k('GOODS_RECEIPT'), k('PRODUCTION_CONSUME'), k('SPLIT_OUT'), k('SPLIT_IN'), k('TRANSFER_OUT'), k('TRANSFER_IN')];

export default function LedgerPage({ kind }: { kind: 'movements' | 'reservations' }) {
  return kind === 'movements' ? <Movements /> : <Reservations />;
}

function Movements() {
  const t = useT();
  const warehouses = useLoad<Warehouse[]>('/api/warehouses').data ?? [];
  const [filter, setFilter] = useState({ warehouseId: '', type: '' });
  const [older, setOlder] = useState<Movement[]>([]);
  const [busy, setBusy] = useState(false);
  const [end, setEnd] = useState(false);
  const pushToast = useAppStore(s => s.pushToast);
  const list = useLoad<Movement[]>('/api/stock/movements' + query({ ...filter, limit: 100 }), older.length === 0);
  useEffect(() => { setOlder([]); setEnd(false); }, [list.data]);
  const rows = list.data && [...list.data, ...older];
  const more = async () => {
    setBusy(true);
    try { const next = await api.get<Movement[]>('/api/stock/movements' + query({ ...filter, limit: 100, beforeId: rows!.at(-1)!.id })); setOlder(o => [...o, ...next]); setEnd(next.length < 100); }
    catch (error) { pushToast('error', describe(error)); } finally { setBusy(false); }
  };
  return <div className="space-y-6">
    <PageHeader title={t('Stock movements')} subtitle={t('Entries cannot be changed or deleted. Corrections are new entries.')} />
    <Card>
      <div className="flex flex-wrap gap-2 mb-4">
        <Filter label={t('Warehouse')} value={filter.warehouseId} onChange={warehouseId => setFilter(f => ({ ...f, warehouseId }))} options={warehouses.map(w => ({ value: w.id, label: w.name }))} />
        <Filter label={t('Type')} value={filter.type} onChange={type => setFilter(f => ({ ...f, type }))} options={TYPES.map(v => ({ value: v, label: t(v) }))} />
      </div>
      <DataTable caption={t('Stock movements')} rows={rows} loading={list.loading || busy} error={list.error} retry={list.reload} rowKey={m => m.id} onMore={!end && (rows?.length ?? 0) >= 100 ? more : undefined}
        columns={[{ label: t('Time'), nowrap: true, value: m => format.time(m.createdAt) }, { label: t('Type'), value: m => <Badge tone={m.quantity >= 0 ? 'success' : 'warning'}>{t(m.movementType)}</Badge> },
          { label: t('Component'), value: m => <><span className="font-mono text-xs font-semibold">{m.mpn}</span><span className="block text-xs" style={{ color: 'var(--rm-muted)' }}>{m.componentName}</span></> },
          { label: t('Reel'), mono: true, value: m => m.reelCode }, { label: t('Warehouse'), value: m => m.warehouseName }, { label: t('Change'), right: true, value: m => <strong>{m.quantity > 0 ? '+' : ''}{format.number(m.quantity)}</strong> },
          { label: t('Before'), right: true, value: m => format.number(m.quantityBefore) }, { label: t('After'), right: true, value: m => format.number(m.quantityAfter) }, { label: t('Reason'), value: m => m.reason }, { label: t('User'), value: m => m.performedByUsername }]} />
    </Card>
  </div>;
}

function Reservations() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const [status, setStatus] = useState('Active');
  const list = useLoad<Reservation[]>('/api/stock/reservations' + query({ status }), true);
  const warehouses = useLoad<Warehouse[]>('/api/warehouses').data ?? [];
  const [creating, setCreating] = useState(false);
  const [releasing, setReleasing] = useState<Reservation | null>(null);
  return <div className="space-y-6">
    <PageHeader title={t('Reservations')} subtitle={t('Expired reservations are released automatically.')} actions={can('inventory.operate') && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setCreating(true)}><Icon icon={faPlus} /> {t('Reserve stock')}</button>} />
    <Card>
      <div className="mb-4"><Filter label={t('Status')} value={status} onChange={setStatus} options={['Active', 'Released', 'Consumed'].map(v => ({ value: v, label: t(v) }))} /></div>
      <DataTable caption={t('Reservations')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.id}
        columns={[{ label: t('Code'), mono: true, value: r => r.reservationCode }, { label: t('Component'), value: r => <><span className="font-mono text-xs font-semibold">{r.mpn}</span><span className="block text-xs" style={{ color: 'var(--rm-muted)' }}>{r.componentName}</span></> },
          { label: t('Reel'), mono: true, value: r => r.reelCode }, { label: t('Warehouse'), value: r => r.warehouseName }, { label: t('Quantity'), right: true, value: r => format.number(r.quantity) }, { label: t('Open'), right: true, value: r => format.number(r.quantity - r.releasedQuantity - r.consumedQuantity) },
          { label: t('For'), value: r => `${t(r.referenceType)}${r.referenceId ? ' #' + r.referenceId : ''}` }, { label: t('Expires'), nowrap: true, value: r => r.expiresAt && format.time(r.expiresAt) }, { label: t('Status'), value: r => <Badge tone={r.status === 'Active' ? 'warning' : 'neutral'}>{t(r.status)}</Badge> }]}
        actions={can('inventory.operate') ? r => r.status === 'Active' && <Action onClick={() => setReleasing(r)}>{t('Release')}</Action> : undefined} />
    </Card>
    <FormDialog open={creating} title={t('Reserve stock')} submit={t('Reserve')} onClose={() => setCreating(false)} initial={{ warehouseId: warehouses.find(w => w.isDefault)?.id }}
      fields={[{ name: 'component', label: t('Component'), type: 'part', required: true }, { name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) },
        { name: 'quantity', label: t('Quantity'), type: 'number', min: 1, required: true, hint: t('Must fit on one reel.') }, { name: 'expiresAt', label: t('Expires'), type: 'datetime-local' }]}
      onSubmit={async ({ component, ...values }) => { await api.post('/api/stock/reservations', { ...values, componentId: component, warehouseId: Number(values.warehouseId), referenceType: 'Manual' }); pushToast('success', t('Stock reserved.')); await list.reload(); }} />
    <FormDialog open={releasing !== null} title={t('Release {{name}}?', { name: releasing?.reservationCode ?? '' })} submit={t('Release')} onClose={() => setReleasing(null)}
      onSubmit={async () => { await api.post(`/api/stock/reservations/${releasing!.id}/release`); pushToast('success', t('Reservation released.')); await list.reload(); }}>
      <p>{t('The reserved quantity becomes free stock again.')}{releasing?.referenceType === 'ProductionOrder' && ' ' + t('A running production order loses this material.')}</p>
    </FormDialog>
  </div>;
}

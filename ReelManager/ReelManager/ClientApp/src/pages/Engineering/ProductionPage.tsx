import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, LoadingState, Modal, PageHeader } from '@/components/common/UI';

interface Order { id: number; orderNumber: string; projectName: string; bomName: string; revisionCode: string; warehouseName: string; plannedQuantity: number; completedQuantity: number; failedQuantity: number; status: string; estimatedCost: number; actualCost: number; currency: string; createdAt: string }
interface PickList { order: Order; items: { id: number; componentId: number; manufacturerPartNumber: string; name: string; referenceDesignators?: string; requiredQuantity: number; consumedQuantity: number }[]; picks: { componentId: number; reelId: number; reelCode: string; locationCode?: string; lotNumber?: string; quantity: number; isBlocked: boolean }[]; consumption: { componentId: number; reelCode: string; quantity: number; lotNumber?: string; unitCost: number }[] }
const tone = (s: string) => s === 'Completed' ? 'success' : s === 'Cancelled' ? 'neutral' : 'warning';

export default function ProductionPage() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<Order[]>('/api/production/orders', true);
  const boms = useLoad<{ id: number; projectId: number; projectCode: string; name: string; activeRevisionCode: string }[]>(can('projects.view') ? '/api/bom' : null).data ?? [];
  const warehouses = useLoad<{ id: number; name: string; isActive: boolean; isDefault: boolean }[]>(can('inventory.view') ? '/api/warehouses' : null).data ?? [];
  const [creating, setCreating] = useState(false);
  const [dialog, setDialog] = useState<{ kind: 'start' | 'complete' | 'cancel' | 'pick'; order: Order } | null>(null);
  const manage = can('production.manage'), order = dialog?.order;
  const run = async (action: string, body: unknown, message: string) => { await api.post(`/api/production/orders/${order!.id}/${action}`, body, 120_000); pushToast('success', message); await list.reload(); };
  return <div className="space-y-6">
    <PageHeader title={t('Production orders')} actions={manage && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setCreating(true)}><Icon icon={faPlus} /> {t('New order')}</button>} />
    <Card><DataTable caption={t('Production orders')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={o => o.id}
      columns={[{ label: t('Order'), mono: true, value: o => o.orderNumber }, { label: t('Project'), value: o => <><span className="font-medium">{o.projectName}</span><span className="block text-xs">{o.bomName} · {o.revisionCode}</span></> }, { label: t('Warehouse'), value: o => o.warehouseName }, { label: t('Planned'), right: true, value: o => format.number(o.plannedQuantity) },
        { label: t('Passed / failed'), right: true, value: o => o.status === 'Completed' ? `${format.number(o.completedQuantity)} / ${format.number(o.failedQuantity)}` : null }, { label: t('Cost'), right: true, nowrap: true, value: o => format.money(o.status === 'Completed' ? o.actualCost : o.estimatedCost, o.currency) }, { label: t('Status'), value: o => <Badge tone={tone(o.status)}>{t(o.status)}</Badge> }]}
      actions={o => <><Action onClick={() => setDialog({ kind: 'pick', order: o })}>{t('Pick list')}</Action>
        {manage && o.status === 'Planned' && <Action onClick={() => setDialog({ kind: 'start', order: o })}>{t('Start')}</Action>}
        {manage && ['Planned', 'InProgress'].includes(o.status) && <><Action onClick={() => setDialog({ kind: 'complete', order: o })}>{t('Complete')}</Action><Action danger onClick={() => setDialog({ kind: 'cancel', order: o })}>{t('Cancel order')}</Action></>}</>} /></Card>
    <FormDialog open={creating} title={t('New order')} submit={t('Create')} onClose={() => setCreating(false)} initial={{ warehouseId: warehouses.find(w => w.isDefault)?.id, plannedQuantity: 1 }}
      fields={[{ name: 'bomId', label: t('Bill of materials'), type: 'select', required: true, wide: true, options: boms.map(b => ({ value: b.id, label: `${b.projectCode} · ${b.name} (${b.activeRevisionCode})` })) }, { name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) },
        { name: 'plannedQuantity', label: t('Boards'), type: 'number', min: 1, required: true }, { name: 'plannedStartDate', label: t('Planned start'), type: 'date' }, { name: 'notes', label: t('Notes') }]}
      onSubmit={async v => { const bom = boms.find(b => b.id === Number(v.bomId))!; await api.post('/api/production/orders', { ...v, bomId: bom.id, projectId: bom.projectId, warehouseId: Number(v.warehouseId) }); pushToast('success', t('Saved.')); await list.reload(); }} />
    <FormDialog open={dialog?.kind === 'start'} title={t('Start {{name}}?', { name: order?.orderNumber ?? '' })} submit={t('Reserve and start')} onClose={() => setDialog(null)} onSubmit={() => run('start', {}, t('Order started.'))}><p>{t('Reserves all material of the order. If anything is missing, nothing is reserved.')}</p></FormDialog>
    <FormDialog open={dialog?.kind === 'complete'} title={t('Complete {{name}}', { name: order?.orderNumber ?? '' })} submit={t('Complete and consume')} onClose={() => setDialog(null)} initial={{ completedQuantity: order?.plannedQuantity, failedQuantity: 0 }}
      fields={[{ name: 'completedQuantity', label: t('Passed boards'), type: 'number', min: 0, required: true }, { name: 'failedQuantity', label: t('Failed boards'), type: 'number', min: 0, required: true }, { name: 'serialBatchCode', label: t('Batch code'), hint: t('Leave blank to create one.') }, { name: 'notes', label: t('Notes') }]}
      onSubmit={v => run('complete', v, t('Order completed. Material was consumed.'))}><p className="text-sm">{t('Passed and failed boards must add up to {{count}}. The material of all boards leaves stock.', { count: format.number(order?.plannedQuantity) })}</p></FormDialog>
    <FormDialog open={dialog?.kind === 'cancel'} title={t('Cancel {{name}}?', { name: order?.orderNumber ?? '' })} submit={t('Cancel order')} danger onClose={() => setDialog(null)} onSubmit={() => run('cancel', {}, t('Order cancelled.'))}><p>{t('All reservations of the order are released. A cancelled order cannot be reopened.')}</p></FormDialog>
    <PickDialog id={dialog?.kind === 'pick' ? dialog.order.id : null} onClose={() => setDialog(null)} />
  </div>;
}

function PickDialog({ id, onClose }: { id: number | null; onClose: () => void }) {
  const t = useT();
  const data = useLoad<PickList>(id ? `/api/production/orders/${id}` : null), d = data.data;
  return <Modal open={id !== null} title={t('Pick list {{name}}', { name: d?.order.orderNumber ?? '' })} maxWidth="max-w-4xl" onClose={onClose}>
    {!d ? (data.error ? <p role="alert">{describe(data.error)}</p> : <LoadingState />) : <div className="space-y-5">
      <p className="text-sm">{d.order.projectName} · {d.order.bomName} · {d.order.revisionCode} · {d.order.warehouseName} · {t(d.order.status)}</p>
      {d.order.status === 'Planned' && <p className="rm-note">{t('Start the order to reserve reels.')}</p>}
      <DataTable caption={t('Pick list')} rows={d.items} rowKey={i => i.id} columns={[{ label: t('Component'), value: i => <><span className="font-mono text-xs font-semibold">{i.manufacturerPartNumber}</span><span className="block text-xs">{i.name}</span></> }, { label: t('References'), mono: true, value: i => i.referenceDesignators }, { label: t('Needed'), right: true, value: i => format.number(i.requiredQuantity) },
        { label: t('Reels to fetch'), value: i => { const rows = d.order.status === 'Completed' ? d.consumption : d.picks; const reels = rows.filter(p => p.componentId === i.componentId); return reels.length ? <ul className="space-y-1">{reels.map((p, n) => <li key={n} className="text-xs"><span className="font-mono font-semibold">{p.reelCode}</span> × {format.number(p.quantity)}{'locationCode' in p && p.locationCode ? ` · ${p.locationCode}` : ''}{p.lotNumber ? ` · ${t('Lot')} ${p.lotNumber}` : ''}{'isBlocked' in p && p.isBlocked && <> <Badge tone="danger">{t('Unusable')}</Badge></>}</li>)}</ul> : null; } }]} />
      <div className="flex justify-end"><button type="button" className="rm-btn rm-btn-secondary" onClick={() => window.print()}>{t('Print')}</button></div>
    </div>}
  </Modal>;
}

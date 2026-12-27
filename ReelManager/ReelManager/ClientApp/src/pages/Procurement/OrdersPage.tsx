import { useEffect, useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, LoadingState, Modal, PageHeader } from '@/components/common/UI';
import { PartPicker, type Part } from '@/components/data/PartPicker';
import { MSL, STOCK_FORMS } from '@/pages/Reels/ReelsPage';

interface Order { id: number; orderNumber: string; supplierName: string; warehouseId?: number; warehouseName?: string; currency: string; totalAmount: number; itemCount: number; status: string; orderDate: string; expectedDeliveryDate?: string }
interface Line { id: number; manufacturerPartNumber: string; name: string; orderedQuantity: number; receivedQuantity: number; unitPrice: number; lineTotal: number }
interface Place { id: number; name: string; code: string; warehouseId: number; isActive: boolean; isDefault?: boolean }
interface Draft { key: number; part: Part | null; quantity: string; price: string }
let nextKey = 1;
const blank = (): Draft => ({ key: nextKey++, part: null, quantity: '1', price: '0' });

export default function OrdersPage() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<Order[]>('/api/purchase-orders', true);
  const suppliers = useLoad<{ id: number; name: string; isActive: boolean; defaultCurrency: string }[]>('/api/suppliers').data ?? [];
  const warehouses = useLoad<Place[]>(can('inventory.view') ? '/api/warehouses' : null).data ?? [];
  const [lines, setLines] = useState<Draft[]>([]);
  const [creating, setCreating] = useState(false);
  const [dialog, setDialog] = useState<{ kind: 'items' | 'receive' | 'cancel'; order: Order } | null>(null);
  const manage = can('procurement.manage'), open = (o: Order) => ['Ordered', 'PartiallyReceived'].includes(o.status);
  const set = (key: number, change: Partial<Draft>) => setLines(all => all.map(l => l.key === key ? { ...l, ...change } : l));
  const subtotal = lines.reduce((sum, l) => sum + Number(l.quantity || 0) * Number(l.price || 0), 0);
  return <div className="space-y-6">
    <PageHeader title={t('Purchase orders')} actions={manage && <button type="button" className="rm-btn rm-btn-primary" onClick={() => { setLines([blank()]); setCreating(true); }}><Icon icon={faPlus} /> {t('New order')}</button>} />
    <Card><DataTable caption={t('Purchase orders')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={o => o.id}
      columns={[{ label: t('Order'), mono: true, value: o => o.orderNumber }, { label: t('Supplier'), value: o => <span className="font-medium">{o.supplierName}</span> }, { label: t('Warehouse'), value: o => o.warehouseName }, { label: t('Lines'), right: true, value: o => o.itemCount }, { label: t('Total'), right: true, nowrap: true, value: o => format.money(o.totalAmount, o.currency) },
        { label: t('Ordered on'), value: o => format.day(o.orderDate) }, { label: t('Expected'), value: o => o.expectedDeliveryDate && format.day(o.expectedDeliveryDate) }, { label: t('Status'), value: o => <Badge tone={o.status === 'Received' ? 'success' : o.status === 'Cancelled' ? 'neutral' : 'warning'}>{t(o.status)}</Badge> }]}
      actions={o => <><Action onClick={() => setDialog({ kind: 'items', order: o })}>{t('Lines')}</Action>{manage && open(o) && <><Action onClick={() => setDialog({ kind: 'receive', order: o })}>{t('Receive goods')}</Action><Action danger onClick={() => setDialog({ kind: 'cancel', order: o })}>{t('Cancel order')}</Action></>}</>} /></Card>
    <FormDialog open={creating} title={t('New order')} submit={t('Create')} maxWidth="max-w-3xl" onClose={() => setCreating(false)} initial={{ currency: 'USD', shippingCost: 0, taxAmount: 0, warehouseId: warehouses.find(w => w.isDefault)?.id }}
      fields={[{ name: 'supplierId', label: t('Supplier'), type: 'select', required: true, options: suppliers.filter(s => s.isActive).map(s => ({ value: s.id, label: `${s.name} (${s.defaultCurrency})` })) }, { name: 'warehouseId', label: t('Deliver to'), type: 'select', required: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) },
        { name: 'currency', label: t('Currency'), required: true, minLength: 3, maxLength: 3 }, { name: 'expectedDeliveryDate', label: t('Expected delivery'), type: 'date' }, { name: 'shippingCost', label: t('Shipping'), type: 'number', min: 0, step: 0.0001, required: true }, { name: 'taxAmount', label: t('Tax'), type: 'number', min: 0, step: 0.0001, required: true }, { name: 'notes', label: t('Notes'), wide: true }]}
      onSubmit={async v => { await api.post('/api/purchase-orders', { ...v, currency: v.currency.toUpperCase(), supplierId: Number(v.supplierId), warehouseId: Number(v.warehouseId), items: lines.map(l => ({ componentId: l.part?.id, orderedQuantity: Number(l.quantity), unitPrice: Number(l.price) })) }); pushToast('success', t('Saved.')); await list.reload(); }}>
      {values => <div className="space-y-3">
        {lines.map((l, i) => <fieldset key={l.key} className="border rounded p-3 grid grid-cols-2 sm:grid-cols-4 gap-2" style={{ borderColor: 'var(--rm-line)' }}><legend className="text-xs font-semibold px-1">{t('Line {{number}}', { number: i + 1 })}</legend>
          <div className="col-span-2 sm:col-span-4"><label className="rm-label" htmlFor={'item' + l.key}>{t('Component')} *</label><PartPicker id={'item' + l.key} required value={l.part} onChange={part => set(l.key, { part })} /></div>
          <label><span className="rm-label">{t('Quantity')} *</span><input className="rm-input" type="number" min={1} max={2147483647} required value={l.quantity} onChange={e => set(l.key, { quantity: e.target.value })} /></label>
          <label><span className="rm-label">{t('Unit price')} *</span><input className="rm-input" type="number" min={0} step={0.0001} required value={l.price} onChange={e => set(l.key, { price: e.target.value })} /></label>
          {lines.length > 1 && <div className="self-end"><Action danger onClick={() => setLines(lines.filter(x => x.key !== l.key))}>{t('Remove')}</Action></div>}</fieldset>)}
        <div className="flex flex-wrap items-center justify-between gap-2"><button type="button" className="rm-btn rm-btn-secondary" onClick={() => setLines([...lines, blank()])}>{t('Add line')}</button>
          <strong className="text-sm">{t('Total')}: {format.money(subtotal + Number(values.shippingCost || 0) + Number(values.taxAmount || 0), values.currency?.toUpperCase(), 4)}</strong></div>
      </div>}
    </FormDialog>
    <FormDialog open={dialog?.kind === 'cancel'} title={t('Cancel {{name}}?', { name: dialog?.order.orderNumber ?? '' })} submit={t('Cancel order')} danger onClose={() => setDialog(null)} onSubmit={async () => { await api.post(`/api/purchase-orders/${dialog!.order.id}/cancel`); pushToast('success', t('Order cancelled.')); await list.reload(); }}><p>{t('Open lines are closed. Goods already received stay in stock.')}</p></FormDialog>
    <ItemsDialog order={dialog?.kind === 'items' ? dialog.order : null} onClose={() => setDialog(null)} />
    <ReceiveDialog order={dialog?.kind === 'receive' ? dialog.order : null} warehouses={warehouses} onClose={() => setDialog(null)} done={() => { pushToast('success', t('Goods received. New reels were created.')); void list.reload(); }} />
  </div>;
}

function ItemsDialog({ order, onClose }: { order: Order | null; onClose: () => void }) {
  const t = useT();
  const items = useLoad<Line[]>(order ? `/api/purchase-orders/${order.id}/items` : null);
  return <Modal open={order !== null} title={order?.orderNumber ?? ''} maxWidth="max-w-3xl" onClose={onClose}><DataTable caption={t('Lines')} rows={items.data} error={items.error} retry={items.reload} rowKey={l => l.id}
    columns={[{ label: t('Component'), value: l => <><span className="font-mono text-xs font-semibold">{l.manufacturerPartNumber}</span><span className="block text-xs">{l.name}</span></> }, { label: t('Ordered'), right: true, value: l => format.number(l.orderedQuantity) }, { label: t('Received'), right: true, value: l => format.number(l.receivedQuantity) }, { label: t('Unit price'), right: true, value: l => format.money(l.unitPrice, order?.currency, 4) }, { label: t('Total'), right: true, value: l => format.money(l.lineTotal, order?.currency, 4) }]} /></Modal>;
}

type Entry = { quantity: string; storageLocationId: string; stockForm: string; lotNumber: string; dateCode: string; mslLevel: string; expirationDate: string };
const entry: Entry = { quantity: '', storageLocationId: '', stockForm: 'Reel', lotNumber: '', dateCode: '', mslLevel: '', expirationDate: '' };
function ReceiveDialog({ order, warehouses, onClose, done }: { order: Order | null; warehouses: Place[]; onClose: () => void; done: () => void }) {
  const t = useT();
  const items = useLoad<Line[]>(order ? `/api/purchase-orders/${order.id}/items` : null);
  const locations = useLoad<Place[]>(order ? '/api/locations' : null).data ?? [];
  const [entries, setEntries] = useState<Record<number, Entry>>({});
  useEffect(() => { setEntries({}); }, [order]);
  const open = (items.data ?? []).filter(l => l.orderedQuantity > l.receivedQuantity), any = Object.values(entries).some(e => Number(e.quantity) > 0);
  const set = (id: number, change: Partial<Entry>) => setEntries(all => ({ ...all, [id]: { ...entry, ...all[id], ...change } }));
  return <FormDialog open={order !== null} title={t('Receive goods · {{name}}', { name: order?.orderNumber ?? '' })} submit={t('Receive')} maxWidth="max-w-3xl" disabled={!any} onClose={onClose} initial={{ warehouseId: order?.warehouseId ?? warehouses.find(w => w.isDefault)?.id }}
    fields={[{ name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, disabled: !!order?.warehouseId, options: warehouses.filter(w => w.isActive || w.id === order?.warehouseId).map(w => ({ value: w.id, label: w.name })) }, { name: 'notes', label: t('Delivery note') }]}
    onSubmit={async (v, idempotencyKey) => {
      await api.post('/api/goods-receipts', { purchaseOrderId: order!.id, warehouseId: Number(v.warehouseId), notes: v.notes, idempotencyKey, items: open.filter(l => Number(entries[l.id]?.quantity) > 0).map(l => { const e = entries[l.id]; return { purchaseOrderItemId: l.id, quantityReceived: Number(e.quantity), storageLocationId: e.storageLocationId ? Number(e.storageLocationId) : null, stockForm: e.stockForm, lotNumber: e.lotNumber || null, dateCode: e.dateCode || null, mslLevel: e.mslLevel || null, expirationDate: e.expirationDate || null }; }) }, 120_000);
      done();
    }}>
    {values => !items.data ? (items.error ? <p role="alert">{describe(items.error)}</p> : <LoadingState />) : <div className="space-y-3">{open.map(l => { const e = entries[l.id] ?? entry, pending = l.orderedQuantity - l.receivedQuantity; return <fieldset key={l.id} className="border rounded p-3 grid grid-cols-2 sm:grid-cols-4 gap-2" style={{ borderColor: 'var(--rm-line)' }}>
      <legend className="text-sm px-1"><strong className="font-mono">{l.manufacturerPartNumber}</strong> · {t('{{count}} open', { count: format.number(pending) })}</legend>
      <label><span className="rm-label">{t('Quantity')}</span><input className="rm-input" type="number" min={0} max={pending} value={e.quantity} onChange={x => set(l.id, { quantity: x.target.value })} /></label>
      <label><span className="rm-label">{t('Location')}</span><select className="rm-input" value={e.storageLocationId} onChange={x => set(l.id, { storageLocationId: x.target.value })}><option value="">{t('None')}</option>{locations.filter(p => p.isActive && p.warehouseId === Number(values.warehouseId)).map(p => <option key={p.id} value={p.id}>{p.code}</option>)}</select></label>
      <label><span className="rm-label">{t('Form')}</span><select className="rm-input" value={e.stockForm} onChange={x => set(l.id, { stockForm: x.target.value })}>{STOCK_FORMS.map(f => <option key={f} value={f}>{t(f)}</option>)}</select></label>
      <label><span className="rm-label">{t('Lot')}</span><input className="rm-input" maxLength={191} value={e.lotNumber} onChange={x => set(l.id, { lotNumber: x.target.value })} /></label>
      <label><span className="rm-label">{t('Date code')}</span><input className="rm-input" maxLength={191} value={e.dateCode} onChange={x => set(l.id, { dateCode: x.target.value })} /></label>
      <label><span className="rm-label">{t('MSL')}</span><select className="rm-input" value={e.mslLevel} onChange={x => set(l.id, { mslLevel: x.target.value })}><option value="">{t('None')}</option>{MSL.map(m => <option key={m.value} value={m.value}>{m.label}</option>)}</select></label>
      <label className="col-span-2"><span className="rm-label">{t('Expiry date')}</span><input className="rm-input" type="date" value={e.expirationDate} onChange={x => set(l.id, { expirationDate: x.target.value })} /></label>
    </fieldset>; })}</div>}
  </FormDialog>;
}

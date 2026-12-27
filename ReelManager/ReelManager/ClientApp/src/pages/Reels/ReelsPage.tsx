import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, query, type Paged } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, k, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, Filter, FormDialog, LoadingState, Modal, PageHeader, SearchBox, type Field } from '@/components/common/UI';
import { LabelDialog, type LabelTarget } from '@/pages/Tools/LabelsPage';

export interface Reel {
  id: number; reelCode: string; componentId: number; componentName: string; componentMpn: string; stockForm: string; lotNumber?: string; dateCode?: string; mslLevel?: string;
  currentQuantity: number; availableQuantity: number; reservedQuantity: number; warehouseId: number; warehouseName: string; storageLocationId?: number; locationCode?: string;
  status: string; expirationDate?: string; openedDate?: string; floorLifeHours?: number; exposureHours: number; isExpired: boolean; isFloorLifeExceeded: boolean;
}
interface Place { id: number; name: string; code: string; warehouseId: number; isActive: boolean }
export const STOCK_FORMS = [k('Reel'), k('CutTape'), k('Tray'), k('Tube'), k('Bag'), k('Box'), k('Loose')];
export const MSL = ['1', '2', '2a', '3', '4', '5', '5a', '6'].map(v => ({ value: 'MSL ' + v, label: 'MSL ' + v }));
type Mode = 'expiring' | 'moisture' | 'quarantine';
type Dialog = 'split' | 'move' | 'adjust' | 'status' | 'OPEN' | 'SEAL' | 'BAKE' | 'trace';

export default function ReelsPage({ filterMode }: { filterMode?: Mode }) {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const [filter, setFilter] = useState({ search: '', warehouseId: '', status: '', stockForm: '', page: 1 });
  const change = (values: Partial<typeof filter>) => setFilter(f => ({ ...f, page: 1, ...values }));
  const list = useLoad<Paged<Reel>>('/api/reels' + query({ ...filter, pageSize: 50, expiringOnly: filterMode === 'expiring', moistureOnly: filterMode === 'moisture', quarantineOnly: filterMode === 'quarantine' }), true);
  const warehouses = useLoad<Place[]>(can('inventory.view') ? '/api/warehouses' : null).data ?? [];
  const locations = useLoad<Place[]>(can('inventory.view') ? '/api/locations' : null).data ?? [];
  const [creating, setCreating] = useState(false);
  const [dialog, setDialog] = useState<{ kind: Dialog; reel: Reel } | null>(null);
  const [label, setLabel] = useState<LabelTarget | null>(null);
  const reel = dialog?.reel, manage = can('reels.manage');
  const open = (kind: Dialog, target: Reel) => setDialog({ kind, reel: target });
  const done = async (work: Promise<unknown>) => { await work; pushToast('success', t('Saved.')); await list.reload(); };
  const places: Field[] = [
    { name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) },
    { name: 'storageLocationId', label: t('Location'), type: 'select', options: locations.filter(l => l.isActive).map(l => ({ value: l.id, label: l.code })) }
  ];
  const inWarehouse = (fields: Field[], warehouseId: unknown) => fields.map(f => f.name === 'storageLocationId'
    ? { ...f, options: locations.filter(l => l.isActive && l.warehouseId === Number(warehouseId)).map(l => ({ value: l.id, label: `${l.code} — ${l.name}` })) } : f);
  const [warehouse, setWarehouse] = useState<unknown>(null);
  const number = (v: unknown) => v ? Number(v) : null;
  const titles = { expiring: t('Expiring stock'), moisture: t('Moisture alerts'), quarantine: t('Quarantine') };

  return <div className="space-y-6">
    <PageHeader title={filterMode ? titles[filterMode] : t('Reels')}
      actions={manage && !filterMode && <button type="button" className="rm-btn rm-btn-primary" onClick={() => { setWarehouse(warehouses[0]?.id); setCreating(true); }}><Icon icon={faPlus} /> {t('Add reel')}</button>} />
    <Card>
      <div className="flex flex-wrap gap-2 mb-4">
        <SearchBox value={filter.search} onSearch={search => change({ search })} placeholder={t('Search reel, barcode, lot or part number')} />
        <Filter label={t('Warehouse')} value={filter.warehouseId} onChange={warehouseId => change({ warehouseId })} options={warehouses.map(w => ({ value: w.id, label: w.name }))} />
        <Filter label={t('Form')} value={filter.stockForm} onChange={stockForm => change({ stockForm })} options={STOCK_FORMS.map(v => ({ value: v, label: t(v) }))} />
        {!filterMode && <Filter label={t('Status')} value={filter.status} onChange={status => change({ status })} options={['Active', 'Quarantine', 'Depleted', 'Scrapped', 'Archived'].map(v => ({ value: v, label: t(v) }))} />}
      </div>
      <DataTable caption={t('Reels')} rows={list.data?.items} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.id} page={list.data ?? undefined} onPage={page => change({ page })}
        empty={t('No reels match.')}
        columns={[
          { label: t('Reel'), nowrap: true, value: r => <button type="button" className="rm-link font-mono text-xs font-semibold" onClick={() => open('trace', r)}>{r.reelCode}</button> },
          { label: t('Component'), value: r => <><span className="font-mono text-xs font-semibold">{r.componentMpn}</span><span className="block text-xs" style={{ color: 'var(--rm-muted)' }}>{r.componentName} · {t(r.stockForm)}</span></> },
          { label: t('Lot'), value: r => r.lotNumber },
          { label: t('Place'), value: r => <>{r.warehouseName}{r.locationCode && <span className="block text-xs">{r.locationCode}</span>}</> },
          { label: t('Quantity'), right: true, value: r => format.number(r.currentQuantity) },
          { label: t('Free'), right: true, value: r => format.number(r.availableQuantity) },
          { label: t('Condition'), value: r => <div className="flex flex-wrap gap-1">
            <Badge tone={r.status === 'Active' ? 'success' : r.status === 'Quarantine' ? 'danger' : 'neutral'}>{t(r.status)}</Badge>
            {r.expirationDate && <Badge tone={r.isExpired ? 'danger' : 'neutral'}>{r.isExpired ? t('Expired {{date}}', { date: format.day(r.expirationDate) }) : t('Until {{date}}', { date: format.day(r.expirationDate) })}</Badge>}
            {r.mslLevel && <Badge tone={r.isFloorLifeExceeded ? 'danger' : r.openedDate ? 'warning' : 'neutral'}>{r.mslLevel}{r.floorLifeHours != null && r.exposureHours > 0 ? ` · ${format.number(r.exposureHours, 1)}/${format.number(r.floorLifeHours)} h` : ''}</Badge>}
          </div> }
        ]}
        actions={r => <>
          {can('reels.split') && r.status === 'Active' && <Action disabled={r.availableQuantity < 2} onClick={() => open('split', r)}>{t('Split')}</Action>}
          {manage && !['Archived', 'Scrapped'].includes(r.status) && <Action onClick={() => { setWarehouse(r.warehouseId); open('move', r); }}>{t('Move')}</Action>}
          {can('inventory.operate') && ['Active', 'Depleted'].includes(r.status) && <Action onClick={() => open('adjust', r)}>{t('Adjust')}</Action>}
          {manage && r.mslLevel && r.status === 'Active' && (r.openedDate ? <Action onClick={() => open('SEAL', r)}>{t('Seal bag')}</Action> : <Action onClick={() => open('OPEN', r)}>{t('Open bag')}</Action>)}
          {manage && r.exposureHours > 0 && <Action onClick={() => open('BAKE', r)}>{t('Bake')}</Action>}
          {manage && <Action onClick={() => open('status', r)}>{t('Status')}</Action>}
          {can('tools.labels') && <Action onClick={() => setLabel({ target: 'reel', id: r.id, name: r.reelCode })}>{t('Label')}</Action>}
        </>} />
    </Card>

    <FormDialog open={creating} title={t('Add reel')} submit={t('Add')} onClose={() => setCreating(false)} initial={{ stockForm: 'Reel', currency: 'USD', unitCost: 0 }}
      fields={[{ name: 'component', label: t('Component'), type: 'part', required: true },
        { name: 'initialQuantity', label: t('Quantity'), type: 'number', min: 1, max: 2147483647, required: true }, { name: 'stockForm', label: t('Form'), type: 'select', required: true, options: STOCK_FORMS.map(v => ({ value: v, label: t(v) })) },
        { name: 'unitCost', label: t('Unit cost'), type: 'number', min: 0, step: 0.0001, required: true }, { name: 'currency', label: t('Currency'), required: true, minLength: 3, maxLength: 3 },
        { name: 'lotNumber', label: t('Lot') }, { name: 'dateCode', label: t('Date code') }, { name: 'mslLevel', label: t('MSL'), type: 'select', options: MSL }, { name: 'expirationDate', label: t('Expiry date'), type: 'date' },
        { name: 'barcode', label: t('Barcode'), hint: t('Leave blank to use the reel code.'), mono: true }]}
      onSubmit={(values, _key, raw) => done(api.post('/api/reels', { ...values, componentId: values.component, currency: values.currency.toUpperCase(), warehouseId: number(raw.warehouseId ?? warehouse), storageLocationId: number(raw.storageLocationId) }))}>
      {(values, set) => <PlaceFields fields={inWarehouse(places, values.warehouseId ?? warehouse)} values={{ warehouseId: warehouse, ...values }} set={set} />}
    </FormDialog>
    <FormDialog open={dialog?.kind === 'split'} title={t('Split {{name}}', { name: reel?.reelCode ?? '' })} submit={t('Split')} onClose={() => setDialog(null)} initial={{ splitQuantity: Math.floor((reel?.availableQuantity ?? 2) / 2) }}
      fields={[{ name: 'splitQuantity', label: t('Quantity for the new reel'), type: 'number', min: 1, max: (reel?.availableQuantity ?? 2) - 1, required: true }, { name: 'newStockForm', label: t('Form'), type: 'select', placeholder: t('Same as the source'), options: STOCK_FORMS.map(v => ({ value: v, label: t(v) })) }, { name: 'notes', label: t('Notes'), wide: true }]}
      onSubmit={values => done(api.post(`/api/reels/${reel!.id}/split`, values))}>
      <p className="text-sm">{t('Free quantity: {{count}}. Lot, expiry and moisture data are copied. The total does not change.', { count: format.number(reel?.availableQuantity) })}</p>
    </FormDialog>
    <FormDialog open={dialog?.kind === 'move'} title={t('Move {{name}}', { name: reel?.reelCode ?? '' })} submit={t('Move')} onClose={() => setDialog(null)} initial={{ warehouseId: reel?.warehouseId, storageLocationId: reel?.storageLocationId ?? '' }}
      onSubmit={(_values, _key, raw) => done(api.post(`/api/reels/${reel!.id}/transfer`, { targetWarehouseId: number(raw.warehouseId), targetLocationId: number(raw.storageLocationId), notes: raw.notes || null }))}
      fields={[{ name: 'notes', label: t('Notes'), wide: true }]}>
      {(values, set) => <PlaceFields fields={inWarehouse(places, values.warehouseId)} values={values} set={set} />}
    </FormDialog>
    <FormDialog open={dialog?.kind === 'adjust'} title={t('Adjust {{name}}', { name: reel?.reelCode ?? '' })} submit={t('Record adjustment')} onClose={() => setDialog(null)}
      fields={[{ name: 'quantityDelta', label: t('Change (for example -5)'), type: 'number', min: -(reel?.availableQuantity ?? 0), max: 2147483647, required: true }, { name: 'reason', label: t('Reason'), required: true }, { name: 'notes', label: t('Notes'), wide: true }]}
      onSubmit={values => done(api.post('/api/stock/adjust', { reelId: reel!.id, ...values }))}>
      <p className="text-sm">{t('Recorded quantity: {{count}}. The ledger keeps the old value and adds a correction.', { count: format.number(reel?.currentQuantity) })}</p>
    </FormDialog>
    <FormDialog open={dialog?.kind === 'status'} title={t('Status of {{name}}', { name: reel?.reelCode ?? '' })} submit={t('Change status')} onClose={() => setDialog(null)}
      fields={[{ name: 'status', label: t('Status'), type: 'select', required: true, options: ['Active', 'Quarantine', 'Scrapped', 'Archived'].filter(s => s !== reel?.status).map(v => ({ value: v, label: t(v) })) }, { name: 'notes', label: t('Reason') }]}
      onSubmit={values => done(api.post(`/api/reels/${reel!.id}/status` + query(values)))}>
      <p className="text-sm">{t('Quarantine blocks all free stock of the reel. Scrapped and archived need an empty reel.')}</p>
    </FormDialog>
    {(['OPEN', 'SEAL', 'BAKE'] as const).map(action => <FormDialog key={action} open={dialog?.kind === action} title={`${{ OPEN: t('Open bag'), SEAL: t('Seal bag'), BAKE: t('Bake') }[action]} · ${reel?.reelCode ?? ''}`} submit={t('Record')} onClose={() => setDialog(null)} initial={{ durationHours: 0 }}
      fields={[...(action === 'BAKE' ? [{ name: 'durationHours', label: t('Duration (hours)'), type: 'number', min: 0, step: 0.5, required: true } as Field] : []), { name: 'ambientTempC', label: t('Temperature (°C)'), type: 'number', min: -50, max: 200, step: 0.1 }, { name: 'ambientHumidityPct', label: t('Humidity (%)'), type: 'number', min: 0, max: 100, step: 0.1 }, { name: 'notes', label: t('Notes') }]}
      onSubmit={values => done(api.post(`/api/reels/${reel!.id}/exposure`, { action, ...values }))}>
      <p className="text-sm">{{ OPEN: t('Starts the floor-life clock of {{level}}.', { level: reel?.mslLevel ?? '' }), SEAL: t('Stops the clock. Hours already used are kept.'), BAKE: t('Resets the used hours. Follow the bake time of the manufacturer.') }[action]}</p>
    </FormDialog>)}
    <TraceDialog reel={dialog?.kind === 'trace' ? dialog.reel : null} onClose={() => setDialog(null)} />
    <LabelDialog target={label} onClose={() => setLabel(null)} />
  </div>;
}

function PlaceFields({ fields, values, set }: { fields: Field[]; values: Record<string, any>; set: (v: Record<string, any>) => void }) {
  const t = useT();
  return <div className="grid sm:grid-cols-2 gap-3">{fields.map(f => <label key={f.name} className="block"><span className="rm-label">{f.label}{f.required && ' *'}</span>
    <select className="rm-input" name={f.name} required={f.required} value={values[f.name] ?? ''} onChange={e => set({ [f.name]: e.target.value, ...(f.name === 'warehouseId' && { storageLocationId: '' }) })}>
      <option value="" disabled={f.required}>{f.required ? t('Select') : t('None')}</option>{f.options?.map(o => <option key={o.value} value={o.value}>{o.label}</option>)}
    </select></label>)}</div>;
}

interface Relative { id: number; reelCode: string; parentReelId?: number; initialQuantity: number; currentQuantity: number; warehouseName: string; status: string }
interface Consumption { orderId: number; reelId: number; orderNumber: string; quantityConsumed: number; lotNumber?: string; consumedAt: string }
interface ReelEvent { id: number; eventType: string; quantityDelta: number; quantityAfter: number; performedByUsername?: string; notes?: string; createdAt: string }
function TraceDialog({ reel, onClose }: { reel: Reel | null; onClose: () => void }) {
  const t = useT();
  const family = useLoad<{ reels: Relative[]; consumption: Consumption[] }>(reel ? `/api/reels/${reel.id}/genealogy` : null);
  const history = useLoad<ReelEvent[]>(reel ? `/api/reels/${reel.id}/history` : null);
  return <Modal open={reel !== null} title={t('History of {{name}}', { name: reel?.reelCode ?? '' })} maxWidth="max-w-4xl" onClose={onClose}>
    {!family.data || !history.data ? (family.error ? <p role="alert">{(family.error as Error).message}</p> : <LoadingState />) : <div className="space-y-6">
      <section className="space-y-2"><h3 className="font-bold text-sm">{t('Split family')}</h3>
        <DataTable caption={t('Split family')} rows={family.data.reels} rowKey={r => r.id} columns={[{ label: t('Reel'), mono: true, value: r => r.id === reel?.id ? <strong>{r.reelCode}</strong> : r.reelCode },
          { label: t('Split from'), mono: true, value: r => family.data!.reels.find(x => x.id === r.parentReelId)?.reelCode }, { label: t('Initial'), right: true, value: r => format.number(r.initialQuantity) }, { label: t('Quantity'), right: true, value: r => format.number(r.currentQuantity) }, { label: t('Warehouse'), value: r => r.warehouseName }, { label: t('Status'), value: r => t(r.status) }]} /></section>
      <section className="space-y-2"><h3 className="font-bold text-sm">{t('Used in production')}</h3>
        <DataTable caption={t('Used in production')} rows={family.data.consumption} rowKey={r => `${r.orderId}-${r.reelId}`} empty={t('Not used yet.')} columns={[{ label: t('Order'), mono: true, value: r => r.orderNumber }, { label: t('Quantity'), right: true, value: r => format.number(r.quantityConsumed) }, { label: t('Lot'), value: r => r.lotNumber }, { label: t('Time'), value: r => format.time(r.consumedAt) }]} /></section>
      <section className="space-y-2"><h3 className="font-bold text-sm">{t('Events')}</h3>
        <DataTable caption={t('Events')} rows={history.data} rowKey={r => r.id} columns={[{ label: t('Time'), nowrap: true, value: r => format.time(r.createdAt) }, { label: t('Event'), value: r => t(r.eventType) }, { label: t('Change'), right: true, value: r => format.number(r.quantityDelta) }, { label: t('After'), right: true, value: r => format.number(r.quantityAfter) }, { label: t('User'), value: r => r.performedByUsername }, { label: t('Notes'), value: r => r.notes }]} /></section>
    </div>}
  </Modal>;
}

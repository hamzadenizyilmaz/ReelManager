import { useState } from 'react';
import { faArrowRightFromBracket, faArrowRightToBracket } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, query, type Paged } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, Filter, FormDialog, PageHeader, SearchBox, type Field } from '@/components/common/UI';

interface Balance { componentId: number; sku: string; manufacturerPartNumber: string; name: string; minimumStock: number; totalQuantity: number; availableQuantity: number; reservedQuantity: number; quarantineQuantity: number; blockedQuantity: number; reelCount: number }
interface Place { id: number; name: string; code: string; warehouseId: number; isActive: boolean; isDefault?: boolean }

export default function StockPage({ lowStockOnly = false }: { lowStockOnly?: boolean }) {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const [filter, setFilter] = useState({ search: '', warehouseId: '', page: 1 });
  const change = (values: Partial<typeof filter>) => setFilter(f => ({ ...f, page: 1, ...values }));
  const list = useLoad<Paged<Balance>>('/api/inventory/balances' + query({ ...filter, lowStockOnly, pageSize: 50 }), true);
  const warehouses = useLoad<Place[]>('/api/warehouses').data ?? [];
  const [operation, setOperation] = useState<{ kind: 'in' | 'out'; row?: Balance } | null>(null);
  const start = warehouses.find(w => String(w.id) === filter.warehouseId) ?? warehouses.find(w => w.isDefault);
  const inbound = operation?.kind === 'in';
  const fields: Field[] = [
    { name: 'component', label: t('Component'), type: 'part', required: true },
    { name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) },
    { name: 'quantity', label: t('Quantity'), type: 'number', min: 1, max: 2147483647, required: true },
    ...(inbound ? [{ name: 'unitCost', label: t('Unit cost'), type: 'number', min: 0, step: 0.0001, required: true }, { name: 'currency', label: t('Currency'), required: true, minLength: 3, maxLength: 3 }] as Field[]
      : [{ name: 'strategy', label: t('Pick order'), type: 'select', placeholder: t('Default'), options: [{ value: 'FEFO', label: t('First expiry first') }, { value: 'FIFO', label: t('First in first') }] }] as Field[]),
    { name: 'reason', label: t('Reason'), wide: true }
  ];
  return <div className="space-y-6">
    <PageHeader title={lowStockOnly ? t('Low stock') : t('Stock overview')} subtitle={t('Free stock excludes reserved, quarantined, expired and over-exposed material.')} actions={can('inventory.operate') && <>
      <button type="button" className="rm-btn rm-btn-primary" onClick={() => setOperation({ kind: 'in' })}><Icon icon={faArrowRightToBracket} /> {t('Stock in')}</button>
      <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOperation({ kind: 'out' })}><Icon icon={faArrowRightFromBracket} /> {t('Stock out')}</button>
    </>} />
    <Card>
      <div className="flex flex-wrap gap-2 mb-4">
        <SearchBox value={filter.search} onSearch={search => change({ search })} placeholder={t('Search part number, SKU or name')} />
        <Filter label={t('Warehouse')} value={filter.warehouseId} onChange={warehouseId => change({ warehouseId })} options={warehouses.map(w => ({ value: w.id, label: w.name }))} />
      </div>
      <DataTable caption={t('Stock overview')} rows={list.data?.items} loading={list.loading} error={list.error} retry={list.reload} rowKey={r => r.componentId} page={list.data ?? undefined} onPage={page => change({ page })}
        columns={[
          { label: t('Part number'), value: r => <><span className="font-mono text-xs font-semibold">{r.manufacturerPartNumber}</span><span className="block text-xs" style={{ color: 'var(--rm-muted)' }}>{r.sku}</span></> },
          { label: t('Name'), value: r => r.name },
          { label: t('Total'), right: true, value: r => format.number(r.totalQuantity) },
          { label: t('Free'), right: true, value: r => <strong>{format.number(r.availableQuantity)}</strong> },
          { label: t('Reserved'), right: true, value: r => format.number(r.reservedQuantity) },
          { label: t('Quarantine'), right: true, value: r => format.number(r.quarantineQuantity) },
          { label: t('Unusable'), right: true, value: r => r.blockedQuantity > 0 ? <Badge tone="danger">{format.number(r.blockedQuantity)}</Badge> : 0 },
          { label: t('Minimum'), right: true, value: r => format.number(r.minimumStock) },
          { label: t('Reels'), right: true, value: r => format.number(r.reelCount) }
        ]}
        actions={can('inventory.operate') ? r => <><Action onClick={() => setOperation({ kind: 'in', row: r })}>{t('In')}</Action><Action disabled={r.totalQuantity === 0} onClick={() => setOperation({ kind: 'out', row: r })}>{t('Out')}</Action></> : undefined} />
    </Card>
    <FormDialog open={operation !== null} title={inbound ? t('Stock in') : t('Stock out')} submit={inbound ? t('Add stock') : t('Remove stock')} fields={fields} onClose={() => setOperation(null)}
      initial={{ component: operation?.row ? { id: operation.row.componentId, ...operation.row } : null, warehouseId: start?.id ?? '', unitCost: 0, currency: 'USD' }}
      onSubmit={async (values, operationKey) => {
        const { component, currency, ...rest } = values;
        await api.post('/api/stock/' + operation!.kind, { ...rest, componentId: component, currency: currency?.toUpperCase(), warehouseId: Number(rest.warehouseId), idempotencyKey: operationKey });
        pushToast('success', inbound ? t('Stock added.') : t('Stock removed.')); await list.reload();
      }}>
      <p className="text-sm">{inbound ? t('Creates a new reel. To add to an existing reel, adjust that reel.') : t('Takes from usable reels only. To dispose of expired material, adjust its reel.')}</p>
    </FormDialog>
  </div>;
}

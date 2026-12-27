import { useState } from 'react';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, k, useT } from '@/locales/i18n';
import { Action, Badge, CrudPage, type Field } from '@/components/common/UI';
import { LabelDialog, type LabelTarget } from '@/pages/Tools/LabelsPage';

interface Warehouse { id: number; code: string; name: string; description?: string; address?: string; isDefault: boolean; isActive: boolean; locationCount: number; reelCount: number }
interface Location { id: number; warehouseId: number; warehouseName: string; parentId?: number; code: string; name: string; locationType: string; description?: string; isActive: boolean; reelCount: number }
const TYPES = [k('Zone'), k('Rack'), k('Shelf'), k('Bin')];

export default function PlacesPage({ kind }: { kind: 'warehouses' | 'locations' }) {
  const t = useT();
  const can = useAppStore(s => s.can);
  const warehouses = useLoad<Warehouse[]>(kind === 'locations' ? '/api/warehouses' : null).data ?? [];
  const [label, setLabel] = useState<LabelTarget | null>(null);
  const active: Field = { name: 'isActive', label: t('Active'), type: 'checkbox' };
  const status = (row: { isActive: boolean }) => <Badge tone={row.isActive ? 'success' : 'neutral'}>{row.isActive ? t('Active') : t('Inactive')}</Badge>;
  if (kind === 'warehouses') return <CrudPage<Warehouse> title={t('Warehouses')} path="/api/warehouses" permission="warehouses.manage" defaults={{ isActive: true }} name={w => w.name} canDelete={w => !w.isDefault}
    subtitle={t('A warehouse with history can be closed but not deleted.')}
    columns={[{ label: t('Code'), mono: true, value: w => w.code }, { label: t('Name'), value: w => <span className="font-medium">{w.name} {w.isDefault && <Badge>{t('Default')}</Badge>}</span> }, { label: t('Address'), value: w => w.address },
      { label: t('Locations'), right: true, value: w => format.number(w.locationCount) }, { label: t('Reels'), right: true, value: w => format.number(w.reelCount) }, { label: t('Status'), value: status }]}
    fields={() => [{ name: 'code', label: t('Code'), required: true, mono: true }, { name: 'name', label: t('Name'), required: true }, { name: 'address', label: t('Address'), wide: true }, { name: 'isDefault', label: t('Default warehouse'), type: 'checkbox' }, active, { name: 'description', label: t('Description'), type: 'textarea' }]} />;
  const path = (l: Location, all: Location[]): string => { const parent = all.find(p => p.id === l.parentId); return (parent ? path(parent, all) + ' › ' : '') + l.code; };
  return <>
    <CrudPage<Location> title={t('Storage locations')} path="/api/locations" permission="warehouses.manage" defaults={{ isActive: true, locationType: 'Bin', warehouseId: warehouses.find(w => w.isDefault)?.id }} name={l => l.code} canDelete={() => true}
      subtitle={t('Zone › rack › shelf › bin')}
      columns={all => [{ label: t('Location'), value: l => <span className="font-mono text-xs font-semibold">{path(l, all)}</span> }, { label: t('Name'), value: l => l.name }, { label: t('Type'), value: l => t(l.locationType) }, { label: t('Warehouse'), value: l => l.warehouseName },
        { label: t('Reels'), right: true, value: l => format.number(l.reelCount) }, { label: t('Status'), value: status }]}
      fields={(row, all) => [{ name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, disabled: row !== null, options: warehouses.filter(w => w.isActive || w.id === row?.warehouseId).map(w => ({ value: w.id, label: w.name })) },
        { name: 'parentId', label: t('Inside'), type: 'select', placeholder: t('Top level'), options: all.filter(l => l.id !== row?.id && (!row || l.warehouseId === row.warehouseId)).map(l => ({ value: l.id, label: `${path(l, all)} (${l.warehouseName})` })) },
        { name: 'code', label: t('Code'), required: true, mono: true }, { name: 'name', label: t('Name'), required: true }, { name: 'locationType', label: t('Type'), type: 'select', required: true, options: TYPES.map(v => ({ value: v, label: t(v) })) }, active]}
      toPayload={v => ({ ...v, warehouseId: Number(v.warehouseId), parentId: v.parentId ? Number(v.parentId) : null })}
      actions={can('tools.labels') ? l => <Action onClick={() => setLabel({ target: 'location', id: l.id, name: l.code })}>{t('Label')}</Action> : undefined} />
    <LabelDialog target={label} onClose={() => setLabel(null)} />
  </>;
}

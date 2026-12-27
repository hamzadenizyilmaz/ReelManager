import { useState } from 'react';
import { faDownload, faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, query, type Paged } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, Filter, FormDialog, LoadingState, Modal, PageHeader, SearchBox, type Field, type Values } from '@/components/common/UI';
import { useCategoryName, type Category } from './MasterDataPage';

interface ComponentRow {
  id: number; sku: string; manufacturerPartNumber: string; name: string; categoryId: number; categoryNameEn: string; categoryNameTr: string;
  manufacturerName?: string; packageName?: string; mountingType: string; lifecycleStatus: string; minimumStock: number; unitCost: number; currency: string;
  primaryValue?: string; primaryUnit?: string; totalQuantity: number; availableQuantity: number; reservedQuantity: number; activeReelCount: number; status: string;
}
interface Detail {
  summary: ComponentRow & { description?: string; reorderLevel: number; manufacturerId?: number; packageId?: number; internalPartNumber: string };
  footprint?: string; rohsStatus: string; reachStatus: string; targetStock: number; datasheetUrl?: string; productImageUrl?: string; barcode?: string; tags: string[]; notes?: string;
  attributes: { attributeKey: string; displayValue: string; unit?: string }[];
  datasheets: { id: number; title: string; sourceUrl?: string; version?: string; isPrimary: boolean }[];
  alternatives: { id: number; manufacturerPartNumber: string; name: string; matchType: string; notes?: string }[];
}
interface Named { id: number; name: string; isActive: boolean }

export default function ComponentsPage() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const categoryName = useCategoryName();
  const [filter, setFilter] = useState({ search: '', categoryId: '', manufacturerId: '', status: '', lowStockOnly: false, page: 1 });
  const list = useLoad<Paged<ComponentRow>>('/api/components' + query({ ...filter, pageSize: 50, sortBy: 'mpn', sortDir: 'asc' }));
  const categories = useLoad<Category[]>('/api/categories').data ?? [];
  const makers = useLoad<Named[]>('/api/manufacturers').data ?? [];
  const packages = useLoad<Named[]>('/api/packages').data ?? [];
  const warehouses = useLoad<Named[]>(can('inventory.view') ? '/api/warehouses' : null).data ?? [];
  const [editing, setEditing] = useState<Detail | 'new' | null>(null);
  const [detail, setDetail] = useState<number | null>(null);
  const [archiving, setArchiving] = useState<ComponentRow | null>(null);
  const [importing, setImporting] = useState(false);
  const change = (values: Partial<typeof filter>) => setFilter(f => ({ ...f, page: 1, ...values }));

  const fields: Field[] = [
    { name: 'manufacturerPartNumber', label: t('Part number (MPN)'), required: true, mono: true },
    { name: 'name', label: t('Name'), required: true },
    ...(editing === 'new' ? [{ name: 'sku', label: t('SKU'), hint: t('Leave blank to create one.'), mono: true } as Field] : []),
    { name: 'categoryId', label: t('Category'), type: 'select', required: true, options: categories.map(c => ({ value: c.id, label: categoryName(c) })) },
    { name: 'manufacturerId', label: t('Manufacturer'), type: 'select', options: makers.map(m => ({ value: m.id, label: m.name })) },
    { name: 'packageId', label: t('Package'), type: 'select', options: packages.map(p => ({ value: p.id, label: p.name })) },
    { name: 'mountingType', label: t('Mounting'), type: 'select', required: true, options: ['SMD', 'THT', 'Mechanical'].map(v => ({ value: v, label: t(v) })) },
    { name: 'primaryValue', label: t('Value'), hint: t('For example 100 nF, 4k7 or 3.3 V') },
    { name: 'unitCost', label: t('Unit cost'), type: 'number', min: 0, step: 0.0001, required: true },
    { name: 'currency', label: t('Currency'), required: true, minLength: 3, maxLength: 3 },
    { name: 'minimumStock', label: t('Minimum stock'), type: 'number', min: 0, required: true },
    { name: 'reorderLevel', label: t('Reorder level'), type: 'number', min: 0, required: true },
    { name: 'targetStock', label: t('Target stock'), type: 'number', min: 0, required: true },
    { name: 'lifecycleStatus', label: t('Lifecycle'), type: 'select', required: true, options: ['Active', 'NRND', 'EOL', 'Obsolete'].map(v => ({ value: v, label: t(v) })) },
    { name: 'barcode', label: t('Barcode'), mono: true },
    { name: 'datasheetUrl', label: t('Datasheet address'), type: 'url', maxLength: 2000 },
    { name: 'tags', label: t('Tags'), hint: t('Separate with commas.') },
    { name: 'description', label: t('Description'), type: 'textarea', maxLength: 4000 },
    { name: 'notes', label: t('Notes'), type: 'textarea', maxLength: 4000 }
  ];
  const save = async (values: Values) => {
    const previous = editing !== 'new' ? editing : null;
    const body = {
      ...(previous && { footprint: previous.footprint, rohsStatus: previous.rohsStatus, reachStatus: previous.reachStatus, productImageUrl: previous.productImageUrl, status: previous.summary.status, primaryUnit: null }),
      ...values, currency: values.currency.toUpperCase(), categoryId: Number(values.categoryId), manufacturerId: values.manufacturerId ? Number(values.manufacturerId) : null, packageId: values.packageId ? Number(values.packageId) : null,
      tags: (values.tags ?? '').split(',').map((x: string) => x.trim()).filter(Boolean)
    };
    if (previous) await api.put('/api/components/' + previous.summary.id, body); else await api.post('/api/components', body);
    pushToast('success', t('Saved.')); await list.reload();
  };
  const edit = async (id: number) => {
    try { setEditing(await api.get<Detail>('/api/components/' + id)); } catch (error) { pushToast('error', (error as Error).message); }
  };
  const initial: Values = editing && editing !== 'new'
    ? { ...editing.summary, targetStock: editing.targetStock, datasheetUrl: editing.datasheetUrl, barcode: editing.barcode, notes: editing.notes, tags: editing.tags.join(', '),
        primaryValue: editing.summary.primaryValue && editing.summary.primaryUnit && !/[a-zµΩ%]/i.test(editing.summary.primaryValue) ? `${editing.summary.primaryValue} ${editing.summary.primaryUnit}` : editing.summary.primaryValue }
    : { mountingType: 'SMD', unitCost: 0, currency: 'USD', minimumStock: 0, reorderLevel: 0, targetStock: 0, lifecycleStatus: 'Active' };

  return <div className="space-y-6">
    <PageHeader title={t('Components')} actions={<>
      {can('tools.export') && ['csv', 'xlsx'].map(type => <a key={type} href={`/api/export/components?format=${type}`} className="rm-btn rm-btn-secondary"><Icon icon={faDownload} /> {type.toUpperCase()}</a>)}
      {can('tools.import') && can('components.manage') && can('inventory.operate') && <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setImporting(true)}>{t('Import')}</button>}
      {can('components.manage') && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setEditing('new')}><Icon icon={faPlus} /> {t('Add component')}</button>}
    </>} />
    <Card>
      <div className="flex flex-wrap gap-2 mb-4">
        <SearchBox value={filter.search} onSearch={search => change({ search })} placeholder={t('Search part number, name, SKU, barcode or value')} />
        <Filter label={t('Category')} value={filter.categoryId} onChange={categoryId => change({ categoryId })} options={categories.map(c => ({ value: c.id, label: categoryName(c) }))} />
        <Filter label={t('Manufacturer')} value={filter.manufacturerId} onChange={manufacturerId => change({ manufacturerId })} options={makers.map(m => ({ value: m.id, label: m.name }))} />
        <Filter label={t('Status')} value={filter.status} onChange={status => change({ status })} options={['Active', 'Archived'].map(v => ({ value: v, label: t(v) }))} />
        <label className="flex items-center gap-2 text-sm"><input type="checkbox" checked={filter.lowStockOnly} onChange={e => change({ lowStockOnly: e.target.checked })} />{t('Low stock only')}</label>
      </div>
      <DataTable caption={t('Components')} rows={list.data?.items} loading={list.loading} error={list.error} retry={list.reload} rowKey={c => c.id} page={list.data ?? undefined} onPage={page => change({ page })}
        empty={t('No components match. Add one or change the filter.')}
        columns={[
          { label: t('SKU'), mono: true, value: c => c.sku },
          { label: t('Part number'), value: c => <button type="button" className="rm-link font-mono text-xs font-semibold" onClick={() => setDetail(c.id)}>{c.manufacturerPartNumber}</button> },
          { label: t('Name'), value: c => c.name },
          { label: t('Value'), value: c => [c.primaryValue, c.primaryValue && c.primaryUnit && !/[a-zµΩ%]/i.test(c.primaryValue) ? c.primaryUnit : ''].join(' ').trim() || null },
          { label: t('Category'), value: c => categoryName({ nameEn: c.categoryNameEn, nameTr: c.categoryNameTr }) },
          { label: t('Package'), value: c => c.packageName ?? t(c.mountingType) },
          { label: t('Available'), right: true, value: c => <>{format.number(c.availableQuantity)}{c.minimumStock > 0 && c.availableQuantity <= c.minimumStock && <span className="ml-1.5"><Badge tone="warning">{t('Low')}</Badge></span>}</> },
          { label: t('Unit cost'), right: true, nowrap: true, value: c => format.money(c.unitCost, c.currency, 4) },
          { label: t('Status'), value: c => <Badge tone={c.status === 'Active' ? 'success' : 'neutral'}>{t(c.status)}</Badge> }
        ]}
        actions={c => <>
          <Action onClick={() => setDetail(c.id)}>{t('Details')}</Action>
          {can('components.manage') && <Action onClick={() => void edit(c.id)}>{t('Edit')}</Action>}
          {can('components.delete') && c.status !== 'Archived' && <Action danger onClick={() => setArchiving(c)}>{t('Archive')}</Action>}
        </>} />
    </Card>
    <FormDialog open={editing !== null} title={editing === 'new' ? t('Add component') : t('Edit {{name}}', { name: initial.manufacturerPartNumber ?? '' })} maxWidth="max-w-3xl" fields={fields} initial={initial} submit={t('Save')} onSubmit={save} onClose={() => setEditing(null)} />
    <FormDialog open={archiving !== null} title={t('Archive {{name}}?', { name: archiving?.manufacturerPartNumber ?? '' })} submit={t('Archive')} danger onClose={() => setArchiving(null)}
      onSubmit={async () => { await api.delete('/api/components/' + archiving!.id); pushToast('success', t('Archived.')); await list.reload(); }}>
      <p>{t('The component leaves lists and new documents. History is kept. Components with stock cannot be archived.')}</p>
    </FormDialog>
    <FormDialog open={importing} title={t('Import components')} submit={t('Import and add stock')} onClose={() => setImporting(false)}
      fields={[{ name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, wide: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) }, { name: 'file', label: t('CSV or XLSX file'), type: 'file', required: true, wide: true, accept: '.csv,.xlsx' }]}
      onSubmit={async values => {
        const data = new FormData();
        data.set('warehouseId', values.warehouseId); data.set('file', values.file);
        const result = await api.post<{ imported: number }>('/api/import/components', data, 120_000);
        pushToast('success', t('{{count}} components imported.', { count: result.imported })); await list.reload();
      }}>
      <p className="text-sm">{t('Use the columns of the CSV export. Up to 500 rows and 2 MB. SKUs must be new, TotalQty and AvailableQty must match. One invalid row cancels the whole file.')}</p>
    </FormDialog>
    <DetailDialog id={detail} onClose={() => setDetail(null)} />
  </div>;
}

function DetailDialog({ id, onClose }: { id: number | null; onClose: () => void }) {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const categoryName = useCategoryName();
  const detail = useLoad<Detail>(id ? '/api/components/' + id : null);
  const [form, setForm] = useState<'attributes' | 'datasheet' | 'alternative' | null>(null);
  const d = detail.data, manage = can('components.manage');
  const remove = async (path: string) => {
    try { await api.delete(`/api/components/${id}/${path}`); await detail.reload(); } catch (error) { pushToast('error', (error as Error).message); }
  };
  const facts: [string, React.ReactNode][] = d ? [
    [t('SKU'), d.summary.sku], [t('Category'), categoryName({ nameEn: d.summary.categoryNameEn, nameTr: d.summary.categoryNameTr })], [t('Manufacturer'), d.summary.manufacturerName], [t('Package'), d.summary.packageName],
    [t('Value'), [d.summary.primaryValue, d.summary.primaryUnit].filter(Boolean).join(' · ')], [t('Lifecycle'), t(d.summary.lifecycleStatus)], [t('RoHS'), t(d.rohsStatus)],
    [t('Total'), format.number(d.summary.totalQuantity)], [t('Available'), format.number(d.summary.availableQuantity)], [t('Reserved'), format.number(d.summary.reservedQuantity)], [t('Minimum stock'), format.number(d.summary.minimumStock)], [t('Barcode'), d.barcode]
  ] : [];
  return <>
    <Modal open={id !== null} title={d ? `${d.summary.manufacturerPartNumber} — ${d.summary.name}` : t('Component')} maxWidth="max-w-3xl" onClose={onClose}>
      {!d ? (detail.error ? <p role="alert">{(detail.error as Error).message}</p> : <LoadingState />) : <div className="space-y-6 text-sm">
        {d.summary.description && <p>{d.summary.description}</p>}
        <dl className="grid grid-cols-2 sm:grid-cols-4 gap-3">{facts.map(([label, value]) => <div key={label}><dt className="text-xs" style={{ color: 'var(--rm-muted)' }}>{label}</dt><dd className="font-semibold break-words">{value || '–'}</dd></div>)}</dl>
        <Section title={t('Attributes')} add={manage && (() => setForm('attributes'))} label={t('Edit')}>
          {d.attributes.map(a => <li key={a.attributeKey}><strong>{a.attributeKey}</strong>: {a.displayValue} {a.unit}</li>)}
        </Section>
        <Section title={t('Datasheets')} add={manage && (() => setForm('datasheet'))} label={t('Add')}>
          {d.datasheets.map(s => <li key={s.id} className="flex justify-between gap-2">{s.sourceUrl ? <a className="rm-link break-all" href={s.sourceUrl} target="_blank" rel="noreferrer">{s.title}</a> : s.title}{manage && <Action danger onClick={() => void remove('datasheets/' + s.id)}>{t('Remove')}</Action>}</li>)}
        </Section>
        <Section title={t('Alternatives')} add={manage && (() => setForm('alternative'))} label={t('Add')}>
          {d.alternatives.map(a => <li key={a.id} className="flex justify-between gap-2"><span><strong className="font-mono">{a.manufacturerPartNumber}</strong> — {a.name} ({t(a.matchType)})</span>{manage && <Action danger onClick={() => void remove('alternatives/' + a.id)}>{t('Remove')}</Action>}</li>)}
        </Section>
      </div>}
    </Modal>
    <FormDialog open={form === 'attributes'} title={t('Attributes')} submit={t('Save')} onClose={() => setForm(null)} initial={{ text: d?.attributes.map(a => `${a.attributeKey} = ${a.displayValue}${a.unit ? ' | ' + a.unit : ''}`).join('\n') }}
      fields={[{ name: 'text', label: t('One attribute per line'), type: 'textarea', mono: true, maxLength: 8000, hint: 'tolerance = 1 %' }]}
      onSubmit={async values => {
        const items = (values.text ?? '').split('\n').filter((l: string) => l.trim()).map((l: string) => { const [key, ...rest] = l.split('='); const [value, unit] = rest.join('=').split('|'); return { attributeKey: key.trim(), displayValue: value.trim(), unit: unit?.trim() || null }; });
        await api.put(`/api/components/${id}/attributes`, items); await detail.reload();
      }} />
    <FormDialog open={form === 'datasheet'} title={t('Datasheet')} submit={t('Add')} onClose={() => setForm(null)}
      fields={[{ name: 'title', label: t('Title'), required: true }, { name: 'version', label: t('Version') }, { name: 'sourceUrl', label: t('Address'), type: 'url', required: true, wide: true, maxLength: 2000 }, { name: 'isPrimary', label: t('Primary'), type: 'checkbox' }]}
      onSubmit={async values => { await api.post(`/api/components/${id}/datasheets`, values); await detail.reload(); }} />
    <FormDialog open={form === 'alternative'} title={t('Alternative')} submit={t('Add')} onClose={() => setForm(null)} initial={{ matchType: 'DropIn' }}
      fields={[{ name: 'alternativeComponentId', label: t('Component'), type: 'part', required: true }, { name: 'matchType', label: t('Match'), type: 'select', required: true, options: ['DropIn', 'Functional', 'Similar'].map(v => ({ value: v, label: t(v) })) }, { name: 'notes', label: t('Notes') }]}
      onSubmit={async values => { await api.post(`/api/components/${id}/alternatives`, values); await detail.reload(); }} />
  </>;
}

function Section({ title, add, label, children }: { title: string; add: false | (() => void); label: string; children: React.ReactNode[] }) {
  const t = useT();
  return <section className="space-y-2">
    <div className="flex items-center justify-between"><h3 className="font-bold">{title}</h3>{add && <Action onClick={add}>{label}</Action>}</div>
    {children.length ? <ul className="space-y-1.5">{children}</ul> : <p style={{ color: 'var(--rm-muted)' }}>{t('None')}</p>}
  </section>;
}

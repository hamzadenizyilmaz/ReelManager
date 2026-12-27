import { useState } from 'react';
import { faDownload } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, k, useT } from '@/locales/i18n';
import { Card, DataTable, PageHeader } from '@/components/common/UI';

type Row = Record<string, unknown>;
const REPORTS: Record<string, { title: string; columns: [key: string, label: string, kind?: 'number' | 'money' | 'day' | 'time' | 'code' | 'text'][] }> = {
  valuation: { title: k('Stock value by warehouse'), columns: [['warehouse', k('Warehouse')], ['reels', k('Reels'), 'number'], ['totalQty', k('Quantity'), 'number'], ['totalValue', k('Value'), 'money']] },
  summary: { title: k('Stock by component'), columns: [['sku', k('SKU')], ['manufacturerPartNumber', k('Part number')], ['name', k('Name')], ['totalQuantity', k('Total'), 'number'], ['availableQuantity', k('Free'), 'number'], ['reservedQuantity', k('Reserved'), 'number'], ['quarantineQuantity', k('Quarantine'), 'number'], ['blockedQuantity', k('Unusable'), 'number'], ['minimumStock', k('Minimum'), 'number']] },
  'low-stock': { title: k('Low stock'), columns: [['sku', k('SKU')], ['manufacturerPartNumber', k('Part number')], ['name', k('Name')], ['availableQuantity', k('Free'), 'number'], ['reservedQuantity', k('Reserved'), 'number'], ['minimumStock', k('Minimum'), 'number'], ['reorderLevel', k('Reorder level'), 'number']] },
  expiring: { title: k('Expiry dates'), columns: [['reelCode', k('Reel')], ['manufacturerPartNumber', k('Part number')], ['componentName', k('Name')], ['lotNumber', k('Lot')], ['currentQuantity', k('Quantity'), 'number'], ['expirationDate', k('Expiry date'), 'day'], ['mslLevel', k('MSL')], ['warehouseName', k('Warehouse')]] },
  movements: { title: k('Movements of the last 90 days'), columns: [['createdAt', k('Time'), 'time'], ['movementType', k('Type'), 'code'], ['manufacturerPartNumber', k('Part number')], ['reelCode', k('Reel')], ['warehouseName', k('Warehouse')], ['quantity', k('Change'), 'number'], ['quantityAfter', k('After'), 'number'], ['reason', k('Reason')], ['username', k('User')]] }
};

export default function ReportsPage() {
  const t = useT();
  const can = useAppStore(s => s.can);
  const [type, setType] = useState('valuation');
  const report = useLoad<{ rows: Row[]; totalRows: number; generatedAtUtc: string }>('/api/reports/' + type), d = report.data;
  const show = (row: Row, key: string, kind?: string) => { const v = row[key]; return v == null ? null : kind === 'number' ? format.number(v) : kind === 'money' ? format.money(v, row.currency as string) : kind === 'day' ? format.day(v) : kind === 'time' ? format.time(v) : kind === 'code' ? t(String(v)) : String(v); };
  return <div className="space-y-6">
    <PageHeader title={t('Reports')} actions={can('tools.export') && <><a className="rm-btn rm-btn-secondary" href={`/api/reports/${type}/export`}><Icon icon={faDownload} /> {t('This report as CSV')}</a>{['csv', 'xlsx', 'json'].map(f => <a key={f} className="rm-btn rm-btn-secondary" href={'/api/export/components?format=' + f}><Icon icon={faDownload} /> {t('Catalog')} {f.toUpperCase()}</a>)}</>} />
    <Card>
      <div className="flex flex-wrap items-center gap-3 mb-4"><select className="rm-input !w-auto" aria-label={t('Report')} value={type} onChange={e => setType(e.target.value)}>{Object.entries(REPORTS).map(([key, r]) => <option key={key} value={key}>{t(r.title)}</option>)}</select>
        {d && <span className="text-sm" style={{ color: 'var(--rm-muted)' }}>{t('{{count}} rows · {{time}}', { count: format.number(d.totalRows), time: format.time(d.generatedAtUtc) })}{d.totalRows > d.rows.length && ' · ' + t('The first {{count}} are shown. The CSV contains all.', { count: format.number(d.rows.length) })}</span>}</div>
      <DataTable caption={t(REPORTS[type].title)} rows={d?.rows} loading={report.loading} error={report.error} retry={report.reload} rowKey={r => JSON.stringify(r)} columns={REPORTS[type].columns.map(([key, label, kind]) => ({ label: t(label), right: kind === 'number' || kind === 'money', value: (r: Row) => show(r, key, kind) }))} />
    </Card>
  </div>;
}

import { useEffect, useRef, useState } from 'react';
import { faBarcode, faMagnifyingGlass } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe } from '@/services/api';
import { format, useT } from '@/locales/i18n';
import { Badge, Card, DataTable, PageHeader } from '@/components/common/UI';

interface Row {
  id: number; status: string; name: string; manufacturerPartNumber: string; warehouseName: string; code: string; locationType: string; reelCount: number; reelCode: string; componentName: string;
  currentQuantity: number; availableQuantity: number; locationCode?: string; lotNumber?: string; expirationDate?: string; sku: string; manufacturerName?: string; unitCost: number; currency: string;
}
/** Barcode readers type like a keyboard and finish with Enter. The field keeps the focus for the next scan. */
export default function LookupPage({ kind }: { kind: 'finder' | 'scanner' }) {
  const t = useT();
  const scanner = kind === 'scanner';
  const input = useRef<HTMLInputElement>(null);
  const [text, setText] = useState('');
  const [result, setResult] = useState<{ query: string; type: string; rows: Row[] } | null>(null);
  const [error, setError] = useState('');
  const [busy, setBusy] = useState(false);
  useEffect(() => { input.current?.focus(); }, []);
  const search = async (event: React.FormEvent) => {
    event.preventDefault();
    const value = text.trim();
    if (!value || busy) return;
    setBusy(true); setError(''); setResult(null);
    try {
      if (scanner) { const r = await api.get<{ matchType: string; matches: Row[] }>('/api/barcode/lookup?code=' + encodeURIComponent(value)); setResult({ query: value, type: r.matchType, rows: r.matches }); }
      else { const r = await api.get<{ localMatches: Row[] }>('/api/component-search?q=' + encodeURIComponent(value)); setResult({ query: value, type: 'Component', rows: r.localMatches }); }
      if (scanner) setText('');
    } catch (e) { setError(`${value}: ${describe(e)}`); if (scanner) input.current?.select(); }
    finally { setBusy(false); input.current?.focus(); }
  };
  const columns = result?.type === 'Reel' ? [
    { label: t('Reel'), mono: true, value: (r: Row) => <strong>{r.reelCode}</strong> }, { label: t('Component'), value: (r: Row) => `${r.manufacturerPartNumber} — ${r.componentName}` }, { label: t('Quantity'), right: true, value: (r: Row) => format.number(r.currentQuantity) }, { label: t('Free'), right: true, value: (r: Row) => format.number(r.availableQuantity) },
    { label: t('Place'), value: (r: Row) => [r.warehouseName, r.locationCode].filter(Boolean).join(' › ') }, { label: t('Lot'), value: (r: Row) => r.lotNumber }, { label: t('Expiry date'), value: (r: Row) => r.expirationDate && format.day(r.expirationDate) }, { label: t('Status'), value: (r: Row) => <Badge>{t(r.status)}</Badge> }]
    : result?.type === 'Location' ? [{ label: t('Location'), mono: true, value: (r: Row) => <strong>{r.code}</strong> }, { label: t('Name'), value: (r: Row) => r.name }, { label: t('Type'), value: (r: Row) => t(r.locationType) }, { label: t('Warehouse'), value: (r: Row) => r.warehouseName }, { label: t('Reels'), right: true, value: (r: Row) => format.number(r.reelCount) }]
    : [{ label: t('SKU'), mono: true, value: (r: Row) => r.sku }, { label: t('Part number'), mono: true, value: (r: Row) => <strong>{r.manufacturerPartNumber}</strong> }, { label: t('Name'), value: (r: Row) => r.name }, ...(scanner ? [{ label: t('Manufacturer'), value: (r: Row) => r.manufacturerName }, { label: t('Free'), right: true, value: (r: Row) => format.number(r.availableQuantity) }] : [{ label: t('Unit cost'), right: true, value: (r: Row) => format.money(r.unitCost, r.currency, 4) }])];
  return <div className="space-y-6">
    <PageHeader title={scanner ? t('Barcode scanner') : t('Component finder')} subtitle={scanner ? t('Scan or type a reel, SKU, barcode, part number or location.') : t('Searches your own catalog. No distributor is queried.')} />
    <Card>
      <form onSubmit={search} className="flex flex-wrap gap-2 mb-4">
        <input ref={input} className="rm-input flex-1 min-w-[200px]" aria-label={scanner ? t('Code') : t('Search text')} value={text} maxLength={191} onChange={e => setText(e.target.value)} autoComplete="off" />
        <button type="submit" className="rm-btn rm-btn-primary" disabled={busy}>{scanner ? <Icon icon={faBarcode} /> : <Icon icon={faMagnifyingGlass} />} {t('Find')}</button>
      </form>
      <div aria-live="polite">
        {error && <p role="alert" className="rm-alert">{error}</p>}
        {result && <div className="space-y-3">{result.rows.length > 1 && scanner && <p className="rm-note">{t('{{count}} records share this code. Check the manufacturer.', { count: result.rows.length })}</p>}
          <DataTable caption={t('Results for {{name}}', { name: result.query })} rows={result.rows} rowKey={r => r.id} columns={columns} empty={t('No matching component')} /></div>}
      </div>
    </Card>
  </div>;
}

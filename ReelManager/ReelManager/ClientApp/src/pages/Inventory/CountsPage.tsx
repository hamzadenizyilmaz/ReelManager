import { useEffect, useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, LoadingState, Modal, PageHeader } from '@/components/common/UI';

interface Count { id: number; countNumber: string; warehouseName: string; status: string; notes?: string; itemCount: number; createdAt: string; completedAt?: string }
interface Item { id: number; reelCode: string; manufacturerPartNumber: string; locationCode?: string; systemQuantity: number; countedQuantity?: number | null }

export default function CountsPage() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<Count[]>('/api/stock/counts');
  const warehouses = useLoad<{ id: number; name: string; isActive: boolean; isDefault: boolean }[]>('/api/warehouses').data ?? [];
  const [creating, setCreating] = useState(false);
  const [cancelling, setCancelling] = useState<Count | null>(null);
  const [counting, setCounting] = useState<Count | null>(null);
  return <div className="space-y-6">
    <PageHeader title={t('Stock counts')} subtitle={t('A count records every active reel of a warehouse and corrects differences.')} actions={can('inventory.count') && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setCreating(true)}><Icon icon={faPlus} /> {t('Start count')}</button>} />
    <Card><DataTable caption={t('Stock counts')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={c => c.id}
      columns={[{ label: t('Code'), mono: true, value: c => c.countNumber }, { label: t('Warehouse'), value: c => c.warehouseName }, { label: t('Reels'), right: true, value: c => format.number(c.itemCount) }, { label: t('Started'), value: c => format.time(c.createdAt) }, { label: t('Closed'), value: c => c.completedAt && format.time(c.completedAt) },
        { label: t('Status'), value: c => <Badge tone={c.status === 'Open' ? 'warning' : c.status === 'Completed' ? 'success' : 'neutral'}>{t(c.status)}</Badge> }, { label: t('Notes'), value: c => c.notes }]}
      actions={can('inventory.count') ? c => c.status === 'Open' && <>{can('inventory.operate') && <Action onClick={() => setCounting(c)}>{t('Enter quantities')}</Action>}<Action danger onClick={() => setCancelling(c)}>{t('Cancel count')}</Action></> : undefined} /></Card>
    <FormDialog open={creating} title={t('Start count')} submit={t('Start')} onClose={() => setCreating(false)} initial={{ warehouseId: warehouses.find(w => w.isDefault)?.id }}
      fields={[{ name: 'warehouseId', label: t('Warehouse'), type: 'select', required: true, options: warehouses.filter(w => w.isActive).map(w => ({ value: w.id, label: w.name })) }, { name: 'notes', label: t('Notes') }]}
      onSubmit={async v => { await api.post('/api/stock/counts', { ...v, warehouseId: Number(v.warehouseId) }); await list.reload(); }} />
    <FormDialog open={cancelling !== null} title={t('Cancel {{name}}?', { name: cancelling?.countNumber ?? '' })} submit={t('Cancel count')} danger onClose={() => setCancelling(null)}
      onSubmit={async () => { await api.post(`/api/stock/counts/${cancelling!.id}/cancel`); await list.reload(); }}><p>{t('Entered quantities are discarded. Stock does not change.')}</p></FormDialog>
    <CountDialog count={counting} onClose={() => setCounting(null)} saved={() => { pushToast('success', t('Saved.')); void list.reload(); }} />
  </div>;
}

function CountDialog({ count, onClose, saved }: { count: Count | null; onClose: () => void; saved: () => void }) {
  const t = useT();
  const items = useLoad<Item[]>(count ? `/api/stock/counts/${count.id}/items` : null);
  const [entered, setEntered] = useState<Record<number, string>>({});
  const [confirm, setConfirm] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  useEffect(() => { setEntered(Object.fromEntries((items.data ?? []).filter(i => i.countedQuantity != null).map(i => [i.id, String(i.countedQuantity)]))); setConfirm(false); setError(''); }, [items.data]);
  const rows = items.data ?? [], missing = rows.filter(i => !(entered[i.id] ?? '').trim()).length;
  const differences = rows.filter(i => (entered[i.id] ?? '') !== '' && Number(entered[i.id]) !== i.systemQuantity).length;
  const send = async (complete: boolean) => {
    if (busy) return;
    setBusy(true); setError('');
    try {
      await api.post(`/api/stock/counts/${count!.id}/items`, { completeAndReconcile: complete, items: rows.filter(i => (entered[i.id] ?? '') !== '').map(i => ({ itemId: i.id, countedQuantity: Number(entered[i.id]) })) }, 120_000);
      onClose(); saved();
    } catch (e) { setError(describe(e)); setConfirm(false); } finally { setBusy(false); }
  };
  return <Modal open={count !== null} title={t('Count {{name}}', { name: count?.countNumber ?? '' })} maxWidth="max-w-3xl" onClose={() => { if (!busy) onClose(); }}>
    {!items.data ? (items.error ? <p role="alert">{describe(items.error)}</p> : <LoadingState />) : <form className="space-y-4" onSubmit={e => { e.preventDefault(); if (confirm) void send(true); else setConfirm(true); }}>
      <table className="rm-table"><caption className="sr-only">{t('Counted reels')}</caption><thead><tr><th scope="col">{t('Reel')}</th><th scope="col">{t('Part number')}</th><th scope="col">{t('Location')}</th><th scope="col" className="!text-right">{t('Recorded')}</th><th scope="col">{t('Counted')}</th></tr></thead>
        <tbody>{rows.map(i => <tr key={i.id}><td className="font-mono text-xs">{i.reelCode}</td><td className="font-mono text-xs">{i.manufacturerPartNumber}</td><td>{i.locationCode ?? '–'}</td><td className="text-right tabular-nums">{format.number(i.systemQuantity)}</td>
          <td><input className="rm-input !w-32" type="number" min={0} max={2147483647} required={confirm} aria-label={t('Counted quantity of {{name}}', { name: i.reelCode })} value={entered[i.id] ?? ''} onChange={e => { setConfirm(false); setEntered(v => ({ ...v, [i.id]: e.target.value })); }} /></td></tr>)}</tbody></table>
      {confirm && <p role="alert" className="rm-note">{t('{{count}} differences will be booked and the count closed. Press again to confirm.', { count: differences })}</p>}
      {error && <p role="alert" className="rm-alert">{error}</p>}
      <div className="flex flex-wrap justify-end items-center gap-2">
        {missing > 0 && <span className="text-sm mr-auto">{t('{{count}} reels still to count', { count: missing })}</span>}
        <button type="button" className="rm-btn rm-btn-secondary" disabled={busy} onClick={() => void send(false)}>{t('Save draft')}</button>
        <button type="submit" className="rm-btn rm-btn-primary" disabled={busy || missing > 0}>{confirm ? t('Confirm and close') : t('Book differences')}</button>
      </div>
    </form>}
  </Modal>;
}

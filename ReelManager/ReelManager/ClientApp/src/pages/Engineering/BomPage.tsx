import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe, query } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, LoadingState, Modal, PageHeader, type Values } from '@/components/common/UI';
import { PartPicker, type Part } from '@/components/data/PartPicker';

interface Bom { id: number; projectId: number; projectCode: string; projectName: string; name: string; activeRevisionId: number; activeRevisionCode: string; lineCount: number; updatedAt: string }
interface BomLine { id: number; componentId?: number; partNumber?: string; name?: string; referenceDesignators: string; quantityPerBoard: number; scrapPercentage: number; isDnp: boolean }
interface Difference { partNumber: string; change: string; fromQuantity: number; toQuantity: number; fromReferences?: string; toReferences?: string }
interface BomDetail { bom: { id: number; name: string; projectCode: string; activeRevisionId: number; revisionId: number; revisionCode: string }; revisions: { id: number; revisionCode: string; status: string; changeNotes?: string; createdAt: string; createdByUsername?: string; lineCount: number; orderCount: number }[]; items: BomLine[] }
interface Draft { key: number; part: Part | null; references: string; quantity: string; scrap: string; dnp: boolean }
let nextKey = 1;
const blank = (): Draft => ({ key: nextKey++, part: null, references: '', quantity: '1', scrap: '0', dnp: false });
const payload = (lines: Draft[]) => lines.map(l => ({ componentId: l.part?.id, referenceDesignators: l.references.trim(), quantityPerBoard: Number(l.quantity), scrapPercentage: Number(l.scrap), isDnp: l.dnp }));

function LineEditor({ lines, onChange }: { lines: Draft[]; onChange: (lines: Draft[]) => void }) {
  const t = useT();
  const set = (key: number, change: Partial<Draft>) => onChange(lines.map(l => l.key === key ? { ...l, ...change } : l));
  return <div className="space-y-3">
    {lines.map((line, i) => <fieldset key={line.key} className="border rounded p-3 grid grid-cols-2 sm:grid-cols-6 gap-2" style={{ borderColor: 'var(--rm-line)' }}>
      <legend className="text-xs font-semibold px-1">{t('Line {{number}}', { number: i + 1 })}</legend>
      <div className="col-span-2 sm:col-span-6"><label className="rm-label" htmlFor={'part' + line.key}>{t('Component')} *</label><PartPicker id={'part' + line.key} required value={line.part} onChange={part => set(line.key, { part })} /></div>
      <label className="col-span-2 sm:col-span-3"><span className="rm-label">{t('Reference designators')} *</span><input className="rm-input font-mono" required maxLength={4000} placeholder="R1, R2" value={line.references} onChange={e => set(line.key, { references: e.target.value })} /></label>
      <label><span className="rm-label">{t('Per board')} *</span><input className="rm-input" type="number" min={1} max={1000000} required value={line.quantity} onChange={e => set(line.key, { quantity: e.target.value })} /></label>
      <label><span className="rm-label">{t('Scrap %')}</span><input className="rm-input" type="number" min={0} max={100} step={0.0001} required value={line.scrap} onChange={e => set(line.key, { scrap: e.target.value })} /></label>
      <div className="flex flex-col justify-end gap-1"><label className="flex items-center gap-1.5 text-xs" title={t('Do not populate')}><input type="checkbox" checked={line.dnp} onChange={e => set(line.key, { dnp: e.target.checked })} />DNP</label>
        {lines.length > 1 && <Action danger onClick={() => onChange(lines.filter(l => l.key !== line.key))}>{t('Remove')}</Action>}</div>
    </fieldset>)}
    <button type="button" className="rm-btn rm-btn-secondary" onClick={() => onChange([...lines, blank()])}>{t('Add line')}</button>
  </div>;
}

export default function BomPage() {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const list = useLoad<Bom[]>('/api/bom');
  const projects = useLoad<{ id: number; code: string; name: string; status: string }[]>('/api/projects').data ?? [];
  const [lines, setLines] = useState<Draft[]>([]);
  const [creating, setCreating] = useState(false);
  const [importing, setImporting] = useState(false);
  const [detail, setDetail] = useState<Bom | null>(null);
  const [need, setNeed] = useState<Bom | null>(null);
  const project = { name: 'projectId', label: t('Project'), type: 'select' as const, required: true, options: projects.filter(p => p.status !== 'Archived').map(p => ({ value: p.id, label: `${p.code} — ${p.name}` })) };
  return <div className="space-y-6">
    <PageHeader title={t('Bills of materials')} subtitle={t('Production orders keep the revision they were created with.')} actions={<>
      {can('tools.import') && can('bom.manage') && <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setImporting(true)}>{t('Import BOM')}</button>}
      {can('bom.manage') && <button type="button" className="rm-btn rm-btn-primary" onClick={() => { setLines([blank()]); setCreating(true); }}><Icon icon={faPlus} /> {t('New BOM')}</button>}
    </>} />
    <Card><DataTable caption={t('Bills of materials')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={b => b.id}
      columns={[{ label: t('Project'), mono: true, value: b => b.projectCode }, { label: t('Name'), value: b => <span className="font-medium">{b.name}</span> }, { label: t('Active revision'), value: b => b.activeRevisionCode }, { label: t('Lines'), right: true, value: b => format.number(b.lineCount) }, { label: t('Changed'), value: b => format.time(b.updatedAt) }]}
      actions={b => <><Action onClick={() => setNeed(b)}>{t('Material need')}</Action><Action onClick={() => setDetail(b)}>{t('Revisions')}</Action></>} /></Card>
    <FormDialog open={creating} title={t('New BOM')} submit={t('Create')} maxWidth="max-w-3xl" onClose={() => setCreating(false)} initial={{ initialRevisionCode: 'Rev 1.0' }}
      fields={[project, { name: 'name', label: t('Name'), required: true }, { name: 'initialRevisionCode', label: t('Revision'), required: true }]}
      onSubmit={async v => { await api.post('/api/bom', { ...v, projectId: Number(v.projectId), items: payload(lines) }); pushToast('success', t('Saved.')); await list.reload(); }}><LineEditor lines={lines} onChange={setLines} /></FormDialog>
    <FormDialog open={importing} title={t('Import BOM')} submit={t('Import')} onClose={() => setImporting(false)} fields={[project, { name: 'name', label: t('Name'), required: true }, { name: 'file', label: t('CSV or XLSX file'), type: 'file', accept: '.csv,.xlsx', required: true, wide: true }]}
      onSubmit={async v => { const data = new FormData(); for (const key of ['projectId', 'name', 'file']) data.set(key, v[key]); await api.post('/api/bom/import', data, 120_000); pushToast('success', t('Saved.')); await list.reload(); }}>
      <p className="text-sm">{t('One sheet, up to 500 rows and 2 MB. Use existing SKUs and unique reference designators.')} <a className="rm-link" download="bom-template.csv" href="data:text/csv;charset=utf-8,SKU%2CReferenceDesignators%2CQuantityPerBoard%2CScrapPercentage%2CIsDnp%0D%0A">{t('Download template')}</a></p>
    </FormDialog>
    <RevisionDialog bom={detail} onClose={() => setDetail(null)} changed={() => void list.reload()} />
    <NeedDialog bom={need} onClose={() => setNeed(null)} />
  </div>;
}

function RevisionDialog({ bom, onClose, changed }: { bom: Bom | null; onClose: () => void; changed: () => void }) {
  const t = useT();
  const { can, pushToast } = useAppStore();
  const [revision, setRevision] = useState<number | null>(null);
  const data = useLoad<BomDetail>(bom ? `/api/bom/${bom.id}` + query({ revisionId: revision }) : null);
  const [lines, setLines] = useState<Draft[] | null>(null);
  const [diff, setDiff] = useState<{ title: string; changes: Difference[] } | null>(null);
  const d = data.data, manage = can('bom.manage');
  const close = () => { setRevision(null); setDiff(null); onClose(); };
  const compare = async (from: BomDetail['revisions'][number], to: BomDetail['revisions'][number]) => {
    try { const r = await api.get<{ changes: Difference[] }>(`/api/bom/${bom!.id}/compare` + query({ from: from.id, to: to.id })); setDiff({ title: `${from.revisionCode} → ${to.revisionCode}`, changes: r.changes }); } catch (e) { pushToast('error', describe(e)); }
  };
  const activate = async (id: number) => { try { await api.post(`/api/bom/${bom!.id}/revisions/${id}/activate`); await data.reload(); changed(); } catch (e) { pushToast('error', describe(e)); } };
  return <>
    <Modal open={bom !== null} title={bom ? `${bom.projectCode} · ${bom.name}` : ''} maxWidth="max-w-5xl" onClose={close}>
      {!d ? (data.error ? <p role="alert">{describe(data.error)}</p> : <LoadingState />) : <div className="space-y-6">
        <section className="space-y-2">
          <div className="flex flex-wrap items-center justify-between gap-2"><h3 className="font-bold text-sm">{t('Revisions')}</h3>
            {manage && <Action onClick={() => setLines(d.items.map(i => ({ key: nextKey++, part: i.componentId ? { id: i.componentId, manufacturerPartNumber: i.partNumber ?? '', name: i.name ?? '' } : null, references: i.referenceDesignators, quantity: String(i.quantityPerBoard), scrap: String(i.scrapPercentage), dnp: i.isDnp })))}>{t('New revision from {{name}}', { name: d.bom.revisionCode })}</Action>}</div>
          <DataTable caption={t('Revisions')} rows={d.revisions} rowKey={r => r.id} columns={[{ label: t('Revision'), value: r => <button type="button" className="rm-link font-semibold" onClick={() => setRevision(r.id)}>{r.revisionCode}</button> }, { label: t('Status'), value: r => <Badge tone={r.status === 'Active' ? 'success' : 'neutral'}>{t(r.status)}</Badge> },
            { label: t('Changes'), value: r => r.changeNotes }, { label: t('Lines'), right: true, value: r => r.lineCount }, { label: t('Orders'), right: true, value: r => r.orderCount }, { label: t('Created'), value: r => `${format.time(r.createdAt)} ${r.createdByUsername ?? ''}` }]}
            actions={r => <>{manage && r.status !== 'Active' && <Action onClick={() => void activate(r.id)}>{t('Activate')}</Action>}{d.revisions.indexOf(r) < d.revisions.length - 1 && <Action onClick={() => void compare(d.revisions[d.revisions.indexOf(r) + 1], r)}>{t('Compare with previous')}</Action>}
              {can('tools.export') && <a className="rm-btn rm-btn-secondary rm-btn-small" href={`/api/bom/${bom!.id}/export?revisionId=${r.id}`}>CSV</a>}</>} />
        </section>
        {diff && <section className="space-y-2"><h3 className="font-bold text-sm">{t('Differences')} · {diff.title}</h3><DataTable caption={t('Differences')} rows={diff.changes} rowKey={c => c.partNumber} empty={t('No differences.')} columns={[{ label: t('Part number'), mono: true, value: c => c.partNumber }, { label: t('Change'), value: c => <Badge tone={c.change === 'Added' ? 'success' : c.change === 'Removed' ? 'danger' : 'warning'}>{t(c.change)}</Badge> },
          { label: t('Per board'), right: true, value: c => `${c.fromQuantity} → ${c.toQuantity}` }, { label: t('Before'), mono: true, value: c => c.fromReferences }, { label: t('After'), mono: true, value: c => c.toReferences }]} /></section>}
        <section className="space-y-2"><h3 className="font-bold text-sm">{t('Lines of {{name}}', { name: d.bom.revisionCode })}</h3><DataTable caption={t('Lines')} rows={d.items} rowKey={i => i.id} columns={[{ label: t('References'), mono: true, value: i => i.referenceDesignators }, { label: t('Part number'), mono: true, value: i => i.partNumber }, { label: t('Name'), value: i => i.name },
          { label: t('Per board'), right: true, value: i => i.quantityPerBoard }, { label: t('Scrap %'), right: true, value: i => format.number(i.scrapPercentage, 4) }, { label: 'DNP', value: i => i.isDnp ? <Badge>DNP</Badge> : null }]} /></section>
      </div>}
    </Modal>
    <FormDialog open={lines !== null} title={t('New revision')} submit={t('Create and activate')} maxWidth="max-w-3xl" onClose={() => setLines(null)} fields={[{ name: 'revisionCode', label: t('Revision'), required: true }, { name: 'changeNotes', label: t('Changes'), required: true }]}
      onSubmit={async (v: Values) => { await api.post(`/api/bom/${bom!.id}/revisions`, { ...v, items: payload(lines ?? []) }); setRevision(null); pushToast('success', t('Saved.')); await data.reload(); changed(); }}><LineEditor lines={lines ?? []} onChange={setLines} /></FormDialog>
  </>;
}

interface Need { boardQuantity: number; estimatedTotalCost: number; currency?: string; canBuild: boolean; lines: { id: number; referenceDesignators: string; componentName: string; mpn?: string; requiredQuantity: number; availableQuantity: number; missingQuantity: number; status: string; estimatedLineCost: number; alternatives?: { partNumber: string; matchType: string; available: number }[] }[] }
function NeedDialog({ bom, onClose }: { bom: Bom | null; onClose: () => void }) {
  const t = useT();
  const [boards, setBoards] = useState('10');
  const valid = /^[1-9]\d{0,8}$/.test(boards);
  const need = useLoad<Need>(bom && valid ? `/api/bom/${bom.id}/requirements?quantity=${boards}` : null), d = need.data;
  return <Modal open={bom !== null} title={t('Material need · {{name}}', { name: bom?.name ?? '' })} maxWidth="max-w-4xl" onClose={onClose}>
    <div className="space-y-4">
      <div className="flex flex-wrap items-end gap-4">
        <label><span className="rm-label">{t('Boards')}</span><input className="rm-input !w-32" type="number" min={1} value={boards} onChange={e => setBoards(e.target.value)} /></label>
        {d && <><p className="text-sm pb-2">{t('Estimated cost')}: <strong>{format.money(d.estimatedTotalCost, d.currency)}</strong></p><p className="pb-2"><Badge tone={d.canBuild ? 'success' : 'warning'}>{d.canBuild ? t('All material is available') : t('Material is missing')}</Badge></p></>}
      </div>
      <DataTable caption={t('Material need')} rows={valid ? d?.lines : []} loading={need.loading} error={need.error} retry={need.reload} rowKey={l => l.id} empty={t('Enter a number of boards.')}
        columns={[{ label: t('References'), mono: true, value: l => l.referenceDesignators }, { label: t('Component'), value: l => <><span className="font-mono text-xs font-semibold">{l.mpn}</span><span className="block text-xs">{l.componentName}</span></> }, { label: t('Needed'), right: true, value: l => format.number(l.requiredQuantity) }, { label: t('Free'), right: true, value: l => format.number(l.availableQuantity) },
          { label: t('Missing'), right: true, value: l => <strong>{format.number(l.missingQuantity)}</strong> }, { label: t('Alternatives'), value: l => l.alternatives?.length ? l.alternatives.map(a => <span key={a.partNumber} className="block text-xs">{a.partNumber} ({t(a.matchType)}): {format.number(a.available)}</span>) : null },
          { label: t('Cost'), right: true, value: l => format.money(l.estimatedLineCost) }, { label: t('Status'), value: l => <Badge tone={l.status === 'Available' ? 'success' : l.status === 'DNP' ? 'neutral' : 'danger'}>{t(l.status)}</Badge> }]} />
    </div>
  </Modal>;
}

import { useEffect, useState } from 'react';
import { describe, query } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { k, useT } from '@/locales/i18n';
import { Badge, CrudPage, LoadingState, Modal } from '@/components/common/UI';

interface Template { id: number; name: string; targetType: string; widthMm: number; heightMm: number; dpi: number; zplTemplate: string; isDefault: boolean }
export interface LabelTarget { target: 'reel' | 'component' | 'location'; id: number; name: string }
const FIELDS: Record<string, string> = { Reel: 'reelCode mpn sku name quantity lotNumber dateCode mslLevel package warehouse location', Component: 'sku mpn name package', Location: 'code name warehouse' };
const TARGETS = [k('Reel'), k('Component'), k('Location')];

export default function LabelsPage() {
  const t = useT();
  return <CrudPage<Template> title={t('Labels')} path="/api/labels/templates" permission="tools.labels" name={x => x.name} canDelete={x => !x.isDefault} defaults={{ targetType: 'Reel', widthMm: 50, heightMm: 25, dpi: 203, zplTemplate: '^XA^CI28\n^FO16,16^BQN,2,4^FDQA,{{reelCode}}^FS\n^FO130,20^A0N,22,22^FD{{mpn}}^FS\n^XZ' }}
    subtitle={t('ZPL templates for Zebra-compatible printers. Print from a reel or location row.')}
    columns={[{ label: t('Name'), value: x => <span className="font-medium">{x.name} {x.isDefault && <Badge>{t('Default')}</Badge>}</span> }, { label: t('For'), value: x => t(x.targetType) }, { label: t('Size'), nowrap: true, value: x => `${x.widthMm} × ${x.heightMm} mm` }, { label: t('Resolution'), value: x => `${x.dpi} dpi` }]}
    fields={() => [{ name: 'name', label: t('Name'), required: true }, { name: 'targetType', label: t('For'), type: 'select', required: true, options: TARGETS.map(v => ({ value: v, label: t(v) })) }, { name: 'widthMm', label: t('Width (mm)'), type: 'number', min: 10, max: 300, step: 0.1, required: true }, { name: 'heightMm', label: t('Height (mm)'), type: 'number', min: 5, max: 500, step: 0.1, required: true },
      { name: 'dpi', label: t('Resolution'), type: 'select', required: true, options: [203, 300, 600].map(v => ({ value: v, label: v + ' dpi' })) }, { name: 'isDefault', label: t('Default'), type: 'checkbox' },
      { name: 'zplTemplate', label: 'ZPL', type: 'textarea', mono: true, required: true, maxLength: 8000, hint: TARGETS.map(x => `${t(x)}: ${FIELDS[x].split(' ').map(f => `{{${f}}}`).join(' ')}`).join(' · ') }]}
    toPayload={v => ({ ...v, dpi: Number(v.dpi) })} />;
}

export function LabelDialog({ target, onClose }: { target: LabelTarget | null; onClose: () => void }) {
  const t = useT();
  const pushToast = useAppStore(s => s.pushToast);
  const templates = useLoad<Template[]>(target ? '/api/labels/templates' : null);
  const [template, setTemplate] = useState('');
  useEffect(() => { setTemplate(''); }, [target]);
  const label = useLoad<{ reelCode: string; zpl: string; widthMm: number; heightMm: number }>(target ? `/api/labels/zpl/${target.target}/${target.id}` + query({ templateId: template }) : null);
  const [qr, setQr] = useState<string | null>(null);
  useEffect(() => {
    if (!target || !useAppStore.getState().can('tools.barcode')) { setQr(null); return; }
    let url = '', stopped = false;
    void fetch('/api/barcode/qr?ppm=5&content=' + encodeURIComponent(target.name), { credentials: 'include' }).then(r => r.ok ? r.blob() : null).then(b => { if (b && !stopped) setQr(url = URL.createObjectURL(b)); }).catch(() => undefined);
    return () => { stopped = true; setQr(null); URL.revokeObjectURL(url); };
  }, [target]);
  return <Modal open={target !== null} title={t('Label · {{name}}', { name: target?.name ?? '' })} onClose={onClose}>
    <div className="space-y-4">
      <label><span className="rm-label">{t('Template')}</span><select className="rm-input" value={template} onChange={e => setTemplate(e.target.value)}><option value="">{t('Default')}</option>{templates.data?.filter(x => x.targetType.toLowerCase() === target?.target).map(x => <option key={x.id} value={x.id}>{x.name}</option>)}</select></label>
      {label.error ? <p role="alert" className="rm-alert">{describe(label.error)}</p> : !label.data ? <LoadingState /> : <>
        <div className="flex gap-4 items-start">{qr && <img src={qr} alt={t('QR code of {{name}}', { name: target?.name ?? '' })} className="w-24 h-24 bg-white" />}<pre className="rm-pre flex-1 whitespace-pre-wrap break-all" tabIndex={0} aria-label="ZPL">{label.data.zpl}</pre></div>
        <p className="text-xs">{label.data.widthMm} × {label.data.heightMm} mm. {t('Send the file to the printer queue. Physical print quality depends on printer and label stock.')}</p>
        <div className="flex flex-wrap justify-end gap-2">
          <button type="button" className="rm-btn rm-btn-secondary" onClick={() => { navigator.clipboard?.writeText(label.data!.zpl).then(() => pushToast('success', t('Copied.')), () => pushToast('error', t('The browser blocked copying.'))); }}>{t('Copy')}</button>
          <a className="rm-btn rm-btn-primary" download={`${target?.name}.zpl`} href={'data:text/plain;charset=utf-8,' + encodeURIComponent(label.data.zpl)}>{t('Download ZPL')}</a>
        </div></>}
    </div>
  </Modal>;
}

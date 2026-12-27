import { format, k, useT } from '@/locales/i18n';
import { Badge, CrudPage } from '@/components/common/UI';

interface Project { id: number; code: string; name: string; status: string; currentRevision: string; description?: string; pcbLayerCount?: number; bomCount: number; productionOrderCount: number }
const STATES = [k('Active'), k('OnHold'), k('Completed'), k('Archived')];

export default function ProjectsPage() {
  const t = useT();
  return <CrudPage<Project> title={t('Projects')} path="/api/projects" permission="projects.manage" name={p => p.code} defaults={{ status: 'Active', currentRevision: 'Rev 1.0' }}
    columns={[{ label: t('Code'), mono: true, value: p => p.code }, { label: t('Name'), value: p => <span className="font-medium">{p.name}</span> }, { label: t('Revision'), value: p => p.currentRevision }, { label: t('Layers'), right: true, value: p => p.pcbLayerCount },
      { label: t('BOMs'), right: true, value: p => format.number(p.bomCount) }, { label: t('Orders'), right: true, value: p => format.number(p.productionOrderCount) }, { label: t('Status'), value: p => <Badge tone={p.status === 'Active' ? 'success' : 'neutral'}>{t(p.status)}</Badge> }]}
    fields={row => [{ name: 'code', label: t('Code'), required: true, mono: true }, { name: 'name', label: t('Name'), required: true }, { name: 'currentRevision', label: t('Revision'), required: true },
      ...(row ? [{ name: 'status', label: t('Status'), type: 'select' as const, required: true, options: STATES.map(v => ({ value: v, label: t(v) })) }] : []),
      { name: 'pcbLayerCount', label: t('PCB layers'), type: 'number', min: 1, max: 100 }, { name: 'pcbDimensionsMm', label: t('Dimensions (mm)') }, { name: 'pcbThicknessMm', label: t('Thickness (mm)') }, { name: 'pcbSurfaceFinish', label: t('Surface finish') },
      { name: 'description', label: t('Description'), type: 'textarea' }, { name: 'notes', label: t('Notes'), type: 'textarea' }]} />;
}

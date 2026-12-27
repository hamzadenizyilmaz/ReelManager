import { Badge, CrudPage, type Column, type Field } from '@/components/common/UI';
import { useT } from '@/locales/i18n';

export interface Category { id: number; parentId?: number; slug: string; nameEn: string; nameTr: string; sortOrder: number; isActive: boolean; componentCount: number }
interface Master extends Partial<Category> { id: number; name?: string; website?: string; country?: string; footprint?: string; mountingType?: string; pinCount?: number; isActive: boolean }

export const useCategoryName = () => { const tr = document.documentElement.lang === 'tr'; return (c: { nameEn?: string; nameTr?: string }) => (tr ? c.nameTr : c.nameEn) ?? ''; };

export default function MasterDataPage({ kind }: { kind: 'categories' | 'manufacturers' | 'packages' }) {
  const t = useT();
  const categoryName = useCategoryName();
  const active: Field = { name: 'isActive', label: t('Active'), type: 'checkbox' };
  const status: Column<Master> = { label: t('Status'), value: r => <Badge tone={r.isActive ? 'success' : 'neutral'}>{r.isActive ? t('Active') : t('Inactive')}</Badge> };
  const parts: Column<Master> = { label: t('Components'), right: true, value: r => r.componentCount };
  const setup = {
    categories: {
      title: t('Categories'),
      columns: (all: Master[]): Column<Master>[] => [{ label: t('Name'), value: r => <span className="font-medium">{categoryName(r)}</span> }, { label: t('Parent'), value: r => { const p = all.find(x => x.id === r.parentId); return p ? categoryName(p) : null; } }, parts, status],
      fields: (row: Master | null, all: Master[]): Field[] => [{ name: 'nameEn', label: t('English name'), required: true }, { name: 'nameTr', label: t('Turkish name'), required: true },
        { name: 'parentId', label: t('Parent'), type: 'select', options: all.filter(p => p.id !== row?.id).map(p => ({ value: p.id, label: categoryName(p) })) },
        { name: 'sortOrder', label: t('Sort order'), type: 'number' }, active]
    },
    manufacturers: {
      title: t('Manufacturers'),
      columns: [{ label: t('Name'), value: r => <span className="font-medium">{r.name}</span> }, { label: t('Website'), value: r => r.website }, { label: t('Country'), value: r => r.country }, parts, status] as Column<Master>[],
      fields: (): Field[] => [{ name: 'name', label: t('Name'), required: true }, { name: 'website', label: t('Website'), type: 'url' }, { name: 'country', label: t('Country') }, active, { name: 'notes', label: t('Notes'), type: 'textarea' }]
    },
    packages: {
      title: t('Packages'),
      columns: [{ label: t('Name'), value: r => <span className="font-medium">{r.name}</span> }, { label: t('Footprint'), value: r => r.footprint }, { label: t('Mounting'), value: r => r.mountingType }, { label: t('Pins'), right: true, value: r => r.pinCount }, status] as Column<Master>[],
      fields: (): Field[] => [{ name: 'name', label: t('Name'), required: true }, { name: 'footprint', label: t('Footprint') },
        { name: 'mountingType', label: t('Mounting'), type: 'select', required: true, options: ['SMD', 'THT', 'Mechanical'].map(v => ({ value: v, label: t(v) })) },
        { name: 'pinCount', label: t('Pins'), type: 'number', min: 0, max: 5000 }, { name: 'dimensionsMm', label: t('Dimensions (mm)') }, active]
    }
  }[kind];
  return <CrudPage<Master> title={setup.title} path={`/api/${kind}`} permission="components.manage" columns={setup.columns} fields={setup.fields}
    name={r => r.name ?? categoryName(r)} defaults={{ isActive: true, mountingType: 'SMD', sortOrder: 0 }}
    toPayload={values => ({ ...values, parentId: values.parentId ? Number(values.parentId) : null, sortOrder: values.sortOrder ?? 0 })} />;
}

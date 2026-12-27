import { useT } from '@/locales/i18n';
import { Badge, CrudPage } from '@/components/common/UI';

interface Supplier { id: number; code: string; name: string; website?: string; contactName?: string; contactEmail?: string; phone?: string; defaultCurrency: string; leadTimeDays?: number; isActive: boolean }

export default function SuppliersPage() {
  const t = useT();
  return <CrudPage<Supplier> title={t('Suppliers')} path="/api/suppliers" permission="procurement.manage" name={s => s.name} defaults={{ defaultCurrency: 'USD', isActive: true }}
    columns={[{ label: t('Code'), mono: true, value: s => s.code }, { label: t('Name'), value: s => <span className="font-medium">{s.name}</span> }, { label: t('Contact'), value: s => [s.contactName, s.contactEmail, s.phone].filter(Boolean).join(' · ') || null }, { label: t('Currency'), value: s => s.defaultCurrency },
      { label: t('Lead time (days)'), right: true, value: s => s.leadTimeDays }, { label: t('Status'), value: s => <Badge tone={s.isActive ? 'success' : 'neutral'}>{s.isActive ? t('Active') : t('Inactive')}</Badge> }]}
    fields={row => [{ name: 'name', label: t('Name'), required: true }, { name: 'code', label: t('Code'), mono: true, hint: t('Leave blank to create one.') }, { name: 'contactName', label: t('Contact person') }, { name: 'contactEmail', label: t('Email'), type: 'email' }, { name: 'phone', label: t('Phone') }, { name: 'website', label: t('Website'), type: 'url' },
      { name: 'defaultCurrency', label: t('Currency'), required: true, minLength: 3, maxLength: 3 }, { name: 'leadTimeDays', label: t('Lead time (days)'), type: 'number', min: 0, max: 3650 }, { name: 'address', label: t('Address'), type: 'textarea' }, { name: 'notes', label: t('Notes'), type: 'textarea' }, ...(row ? [{ name: 'isActive', label: t('Active'), type: 'checkbox' as const }] : [])]}
    toPayload={v => ({ ...v, defaultCurrency: v.defaultCurrency.toUpperCase() })} />;
}

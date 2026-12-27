import { useState } from 'react';
import { errorCatalog } from '@/services/api';
import { useT } from '@/locales/i18n';
import { Card, DataTable, PageHeader, SearchBox } from '@/components/common/UI';

export default function ErrorsPage() {
  const t = useT();
  const [search, setSearch] = useState('');
  const tr = document.documentElement.lang === 'tr', fold = (s: string) => s.toLocaleLowerCase(tr ? 'tr' : 'en');
  const rows = Object.entries(errorCatalog).map(([code, e]) => ({ code, id: e.id, solution: tr ? e.tr : e.en, cause: tr ? e.causeTr : e.causeEn })).filter(r => fold(Object.values(r).join(' ')).includes(fold(search))).sort((a, b) => a.id.localeCompare(b.id));
  return <div className="space-y-6"><PageHeader title={t('Error codes')} />
    <Card><div className="flex mb-4"><SearchBox value={search} onSearch={setSearch} placeholder={t('Search number or text')} /></div><DataTable caption={t('Error codes')} rows={rows} rowKey={r => r.code} columns={[{ label: t('Number'), mono: true, nowrap: true, value: r => <strong>{r.id}</strong> }, { label: t('Cause'), value: r => r.cause }, { label: t('Solution'), value: r => r.solution }, { label: t('Name'), mono: true, value: r => r.code }]} /></Card></div>;
}

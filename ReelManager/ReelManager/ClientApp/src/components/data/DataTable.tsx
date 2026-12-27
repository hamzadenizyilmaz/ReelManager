import React from 'react';
import { describe } from '@/services/api';
import { useT } from '@/locales/i18n';
import { EmptyState, LoadingState } from '@/components/feedback/Feedback';

export interface Column<T> { label: string; value: (row: T) => React.ReactNode; right?: boolean; mono?: boolean; nowrap?: boolean }

export function DataTable<T>({ caption, rows, columns, rowKey, actions, loading, error, retry, empty, page, onPage, onMore }: {
  caption: string; rows: T[] | null | undefined; columns: Column<T>[]; rowKey: (row: T) => React.Key; actions?: (row: T) => React.ReactNode;
  loading?: boolean; error?: unknown; retry?: () => void; empty?: string;
  page?: { page: number; totalPages: number; totalCount: number }; onPage?: (page: number) => void; onMore?: () => void;
}) {
  const t = useT();
  if (error) return <div role="alert" className="py-8 text-center space-y-3"><p>{describe(error)}</p>
    {retry && <button type="button" className="rm-btn rm-btn-secondary" onClick={retry}>{t('Try again')}</button>}</div>;
  if (!rows) return <LoadingState />;
  if (rows.length === 0 && !loading) return <EmptyState title={empty ?? t('No records found.')} />;
  return <div aria-busy={loading} style={loading ? { opacity: 0.6 } : undefined}>
    <div className="overflow-x-auto" role="region" aria-label={caption} tabIndex={0}>
      <table className="rm-table">
        <caption className="sr-only">{caption}</caption>
        <thead><tr>{columns.map(c => <th key={c.label} scope="col" className={c.right ? '!text-right' : ''}>{c.label}</th>)}{actions && <th scope="col" className="!pl-5">{t('Actions')}</th>}</tr></thead>
        <tbody>{rows.map(row => <tr key={rowKey(row)}>
          {columns.map(c => <td key={c.label} className={`${c.right ? 'text-right tabular-nums' : ''} ${c.mono ? 'font-mono text-xs' : ''} ${c.nowrap ? 'whitespace-nowrap' : ''}`}>{c.value(row) ?? '–'}</td>)}
          {actions && <td><div className="flex flex-wrap items-center gap-x-0.5 min-w-[9rem]">{actions(row)}</div></td>}
        </tr>)}</tbody>
      </table>
    </div>
    {page && onPage && page.totalPages > 1 && <nav className="flex flex-wrap items-center justify-between gap-3 pt-4 text-sm" aria-label={t('Pages')}>
      <span style={{ color: 'var(--rm-muted)' }}>{t('Page {{page}} of {{pages}} · {{total}} records', { page: page.page, pages: page.totalPages, total: page.totalCount })}</span>
      <span className="flex gap-2">
        <button type="button" className="rm-btn rm-btn-secondary" disabled={loading || page.page <= 1} onClick={() => onPage(page.page - 1)}>{t('Previous')}</button>
        <button type="button" className="rm-btn rm-btn-secondary" disabled={loading || page.page >= page.totalPages} onClick={() => onPage(page.page + 1)}>{t('Next')}</button>
      </span>
    </nav>}
    {onMore && <div className="pt-4 text-center"><button type="button" className="rm-btn rm-btn-secondary" disabled={loading} onClick={onMore}>{t('Load older entries')}</button></div>}
  </div>;
}

export function Action({ onClick, children, danger, disabled, label }: { onClick: () => void; children: React.ReactNode; danger?: boolean; disabled?: boolean; label?: string }) {
  return <button type="button" className={`rm-btn rm-btn-small ${danger ? 'rm-btn-danger-quiet' : 'rm-btn-secondary'}`} onClick={onClick} disabled={disabled} aria-label={label} title={label}>{children}</button>;
}

/** Search box that applies the text after a short pause, or at once with Enter. */
export function SearchBox({ value, onSearch, placeholder }: { value: string; onSearch: (text: string) => void; placeholder: string }) {
  const [text, setText] = React.useState(value);
  const apply = React.useRef(onSearch);
  React.useEffect(() => { apply.current = onSearch; });
  React.useEffect(() => { if (text === value) return; const timer = setTimeout(() => apply.current(text), 350); return () => clearTimeout(timer); }, [text, value]);
  return <form role="search" className="flex-1 min-w-[220px]" onSubmit={e => { e.preventDefault(); onSearch(text); }}>
    <input type="search" className="rm-input" aria-label={placeholder} placeholder={placeholder} value={text} maxLength={191} onChange={e => setText(e.target.value)} />
  </form>;
}

export function Filter({ label, value, onChange, options }: { label: string; value: string; onChange: (value: string) => void; options: { value: string | number; label: string }[] }) {
  const t = useT();
  return <select className="rm-input !w-auto max-w-full" aria-label={label} title={label} value={value} onChange={e => onChange(e.target.value)}>
    <option value="">{label}: {t('All')}</option>{options.map(o => <option key={o.value} value={o.value}>{o.label}</option>)}
  </select>;
}

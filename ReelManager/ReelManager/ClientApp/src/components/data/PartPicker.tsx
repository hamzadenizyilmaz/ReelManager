import { useEffect, useId, useRef, useState } from 'react';
import { api, query, type Paged } from '@/services/api';
import { useT } from '@/locales/i18n';

export interface Part { id: number; manufacturerPartNumber: string; name: string; sku?: string; currency?: string }

/** Searches the whole catalog. A plain select stopped at the first 200 components. */
export function PartPicker({ id, value, onChange, required }: { id?: string; value: Part | null; onChange: (part: Part | null) => void; required?: boolean }) {
  const t = useT();
  const list = useId();
  const [text, setText] = useState('');
  const [items, setItems] = useState<Part[]>([]);
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const input = useRef<HTMLInputElement>(null);
  const shown = value ? `${value.manufacturerPartNumber} — ${value.name}` : text;

  useEffect(() => { input.current?.setCustomValidity(required && !value ? t('Choose a component from the list.') : ''); }, [required, value, t]);
  useEffect(() => {
    if (!open) return;
    const controller = new AbortController();
    const timer = setTimeout(() => {
      api.get<Paged<Part>>('/api/components' + query({ search: text, pageSize: 20, sortBy: 'mpn', sortDir: 'asc' }), controller.signal)
        .then(page => { setItems(page.items); setActive(0); }).catch(() => { if (!controller.signal.aborted) setItems([]); });
    }, 200);
    return () => { clearTimeout(timer); controller.abort(); };
  }, [text, open]);

  const choose = (part?: Part) => { if (part) { onChange(part); setOpen(false); } };
  return <div className="relative" onBlur={e => { if (!e.currentTarget.contains(e.relatedTarget)) setOpen(false); }}>
    <input ref={input} id={id} className="rm-input" role="combobox" aria-expanded={open} aria-controls={list} aria-autocomplete="list" autoComplete="off"
      aria-activedescendant={open && items[active] ? list + active : undefined} placeholder={t('Search by part number, name or value')}
      value={shown} onFocus={() => setOpen(true)} onClick={() => setOpen(true)}
      onChange={e => { onChange(null); setText(e.target.value); setOpen(true); }}
      onKeyDown={e => {
        if (e.key === 'ArrowDown') { e.preventDefault(); setOpen(true); setActive(a => Math.min(a + 1, items.length - 1)); }
        else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(a => Math.max(a - 1, 0)); }
        else if (e.key === 'Enter' && open) { e.preventDefault(); choose(items[active]); }
        else if (e.key === 'Escape' && open) { e.stopPropagation(); e.nativeEvent.stopImmediatePropagation(); setOpen(false); }
      }} />
    {open && <ul id={list} role="listbox" className="absolute z-10 left-0 right-0 mt-1 max-h-60 overflow-y-auto rm-card py-1 text-sm">
      {items.map((part, i) => <li key={part.id} id={list + i} role="option" aria-selected={i === active} className="px-3 py-2 cursor-pointer break-words"
        style={i === active ? { background: 'var(--rm-hover)' } : undefined} onMouseDown={e => { e.preventDefault(); choose(part); }}>
        <span className="font-mono font-semibold">{part.manufacturerPartNumber}</span> — {part.name}
      </li>)}
      {items.length === 0 && <li className="px-3 py-2" style={{ color: 'var(--rm-muted)' }}>{t('No matching component')}</li>}
    </ul>}
  </div>;
}

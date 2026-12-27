import React, { useEffect, useId, useRef, useState } from 'react';
import { useT } from '@/locales/i18n';
import { describe, ApiError } from '@/services/api';
import { Modal } from './Modal';
import { PartPicker } from '@/components/data/PartPicker';

export type Values = Record<string, any>;
export interface Field {
  name: string;
  label: string;
  type?: 'text' | 'number' | 'date' | 'datetime-local' | 'password' | 'email' | 'url' | 'textarea' | 'select' | 'checkbox' | 'file' | 'part' | 'checklist';
  required?: boolean; min?: number; max?: number; step?: number | 'any'; minLength?: number; maxLength?: number;
  options?: { value: string | number; label: string; hint?: string }[];
  hint?: string; placeholder?: string; autoComplete?: string; accept?: string; wide?: boolean; mono?: boolean; disabled?: boolean;
  show?: (values: Values) => boolean;
}

export function emptyValue(field: Field) {
  return field.type === 'checkbox' ? false : field.type === 'checklist' ? [] : field.type === 'file' || field.type === 'part' ? null : '';
}

/** Turns form state into a payload: numbers become numbers, blank optional fields become null. */
export function clean(fields: Field[], values: Values): Values {
  const result: Values = {};
  for (const field of fields) {
    if (field.show && !field.show(values)) continue;
    const value = values[field.name];
    result[field.name] = field.type === 'number' ? (value === '' || value == null ? null : Number(value))
      : field.type === 'datetime-local' ? (value ? new Date(value).toISOString() : null)
      : field.type === 'part' ? value?.id ?? null
      : typeof value === 'string' ? (value.trim() === '' ? null : field.type === 'password' ? value : value.trim()) : value;
  }
  return result;
}

export function FieldInput({ field, value, onChange, values }: { field: Field; value: any; onChange: (value: any) => void; values?: Values }) {
  const t = useT();
  const id = useId();
  if (field.show && values && !field.show(values)) return null;
  const common = { id, name: field.name, required: field.required, disabled: field.disabled, 'aria-describedby': field.hint ? id + 'h' : undefined };
  const hint = field.hint && <p id={id + 'h'} className="text-xs mt-1" style={{ color: 'var(--rm-muted)' }}>{field.hint}</p>;
  const wide = field.wide || field.type === 'textarea' || field.type === 'checklist' || field.type === 'part' ? 'sm:col-span-2' : '';
  if (field.type === 'checkbox') return <div className={wide || 'self-end pb-2'}>
    <label className="flex items-center gap-2 text-sm font-medium"><input {...common} required={false} type="checkbox" checked={!!value} onChange={e => onChange(e.target.checked)} />{field.label}</label>{hint}
  </div>;
  if (field.type === 'checklist') return <fieldset className={wide}>
    <legend className="rm-label">{field.label}</legend>
    <div className="grid sm:grid-cols-2 gap-x-4 gap-y-1.5 max-h-72 overflow-y-auto p-1">
      {field.options?.map(option => <label key={option.value} className="flex items-start gap-2 text-sm">
        <input type="checkbox" className="mt-1" name={field.name} value={option.value} disabled={field.disabled} checked={value.includes(option.value)}
          onChange={e => onChange(e.target.checked ? [...value, option.value] : value.filter((v: unknown) => v !== option.value))} />
        <span className="min-w-0 break-words">{option.label}{option.hint && <span className="block text-xs" style={{ color: 'var(--rm-muted)' }}>{option.hint}</span>}</span>
      </label>)}
    </div>{hint}
  </fieldset>;
  return <div className={wide}>
    <label className="rm-label" htmlFor={id}>{field.label}{field.required && <span aria-hidden="true"> *</span>}</label>
    {field.type === 'select' ? <select {...common} className="rm-input" value={value ?? ''} onChange={e => onChange(e.target.value)}>
        <option value="" disabled={field.required}>{field.placeholder ?? (field.required ? t('Select') : t('None'))}</option>
        {field.options?.map(o => <option key={o.value} value={o.value}>{o.label}</option>)}
      </select>
    : field.type === 'textarea' ? <textarea {...common} className={`rm-input ${field.mono ? 'font-mono text-xs' : ''}`} rows={field.mono ? 6 : 3} maxLength={field.maxLength} value={value ?? ''} onChange={e => onChange(e.target.value)} />
    : field.type === 'part' ? <PartPicker id={id} required={field.required} value={value} onChange={onChange} />
    : field.type === 'file' ? <input {...common} className="rm-input" type="file" accept={field.accept} onChange={e => onChange(e.target.files?.[0] ?? null)} />
    : <input {...common} className={`rm-input ${field.mono ? 'font-mono' : ''}`} type={field.type ?? 'text'} min={field.min} max={field.max} step={field.step ?? (field.type === 'number' ? 1 : undefined)}
        minLength={field.minLength} maxLength={field.maxLength ?? (field.type === 'number' ? undefined : 191)} autoComplete={field.autoComplete ?? 'off'} placeholder={field.placeholder}
        value={value ?? ''} onChange={e => onChange(e.target.value)} />}
    {hint}
  </div>;
}

/**
 * The one form dialog of the application. It blocks double submission, keeps the input after an error and closes only
 * after the server confirmed. operationKey stays the same for repeated attempts, so a retry never books twice.
 */
export function FormDialog({ open, title, fields = [], initial, submit, danger, onSubmit, onClose, children, maxWidth, disabled }: {
  open: boolean; title: string; fields?: Field[]; initial?: Values; submit: string; danger?: boolean; disabled?: boolean; maxWidth?: string;
  onSubmit: (values: Values, operationKey: string, raw: Values) => Promise<unknown>; onClose: () => void;
  children?: React.ReactNode | ((values: Values, set: (change: Values) => void) => React.ReactNode);
}) {
  const t = useT();
  const [values, setValues] = useState<Values>({});
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const key = useRef('');
  const source = useRef({ fields, initial });
  source.current = { fields, initial };
  useEffect(() => {
    if (!open) return;
    key.current = crypto.randomUUID();
    setValues({ ...Object.fromEntries(source.current.fields.map(f => [f.name, emptyValue(f)])), ...source.current.initial });
    setError(null);
  }, [open]);

  const set = (change: Values) => { setValues(v => ({ ...v, ...change })); };
  const send = async (event: React.FormEvent) => {
    event.preventDefault();
    if (busy) return;
    setBusy(true); setError(null);
    try { await onSubmit(clean(fields, values), key.current, values); onClose(); }
    catch (e) { setError((e instanceof ApiError && e.code === 'IMPORT_ROW' && e.errors?.[0] ? t('Row {{row}}', { row: e.errors[0] }) + ': ' : '') + describe(e)); }
    finally { setBusy(false); }
  };
  return <Modal open={open} title={title} maxWidth={maxWidth} onClose={() => { if (!busy) onClose(); }}>
    <form onSubmit={send} className="space-y-4">
      {typeof children === 'function' ? children(values, set) : children}
      {fields.length > 0 && <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
        {fields.map(f => <FieldInput key={f.name} field={f} values={values} value={values[f.name] ?? emptyValue(f)} onChange={value => set({ [f.name]: value })} />)}
      </div>}
      {error && <p role="alert" className="rm-alert">{error}</p>}
      <div className="flex justify-end gap-2 pt-1">
        <button type="button" className="rm-btn rm-btn-secondary" disabled={busy} onClick={onClose}>{t('Cancel')}</button>
        <button type="submit" className={`rm-btn ${danger ? 'rm-btn-danger' : 'rm-btn-primary'}`} disabled={busy || disabled}>{busy ? t('Working…') : submit}</button>
      </div>
    </form>
  </Modal>;
}

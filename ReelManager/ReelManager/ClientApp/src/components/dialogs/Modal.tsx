import React, { useEffect, useId, useRef } from 'react';
import { createPortal } from 'react-dom';
import { faXmark } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { useT } from '@/locales/i18n';

const FOCUSABLE = 'button:not([disabled]),[href],input:not([disabled]),select:not([disabled]),textarea:not([disabled]),[tabindex]:not([tabindex="-1"])';
const stack: symbol[] = [];

export function Modal({ open, title, onClose, children, maxWidth = 'max-w-xl' }: {
  open: boolean; title: string; onClose: () => void; children: React.ReactNode; maxWidth?: string;
}) {
  const t = useT();
  const panel = useRef<HTMLDivElement>(null);
  const close = useRef(onClose);
  const label = useId();
  useEffect(() => { close.current = onClose; });

  useEffect(() => {
    if (!open) return;
    const id = Symbol(), previous = document.activeElement as HTMLElement | null;
    stack.push(id);
    const overflow = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    const first = panel.current?.querySelector<HTMLElement>('[data-body] :is(input,select,textarea):not([disabled])') ?? panel.current?.querySelector<HTMLElement>('[data-body] ' + FOCUSABLE);
    (first ?? panel.current)?.focus();
    const onKeyDown = (event: KeyboardEvent) => {
      if (stack.at(-1) !== id) return;
      if (event.key === 'Escape') { event.preventDefault(); close.current(); }
      if (event.key !== 'Tab' || !panel.current) return;
      const items = [...panel.current.querySelectorAll<HTMLElement>(FOCUSABLE)].filter(e => e.offsetParent !== null);
      const [start, end] = [items[0], items.at(-1)];
      if (!panel.current.contains(document.activeElement)) { event.preventDefault(); start?.focus(); }
      else if (event.shiftKey && document.activeElement === start) { event.preventDefault(); end?.focus(); }
      else if (!event.shiftKey && document.activeElement === end) { event.preventDefault(); start?.focus(); }
    };
    document.addEventListener('keydown', onKeyDown);
    return () => {
      document.removeEventListener('keydown', onKeyDown);
      stack.splice(stack.indexOf(id), 1);
      document.body.style.overflow = overflow;
      previous?.focus?.();
    };
  }, [open]);

  if (!open) return null;
  return createPortal(
    <div className="fixed inset-0 z-50 flex items-center justify-center p-3 sm:p-4" style={{ background: 'rgba(24, 26, 47, 0.55)' }}>
      <div ref={panel} role="dialog" aria-modal="true" aria-labelledby={label} tabIndex={-1}
        className={`rm-card w-full ${maxWidth} max-h-[92vh] flex flex-col`} style={{ boxShadow: 'var(--rm-shadow-lg)' }}>
        <div className="flex items-center justify-between gap-3 px-4 py-3 border-b" style={{ borderColor: 'var(--rm-line)' }}>
          <h2 id={label} className="text-base font-semibold break-words min-w-0">{title}</h2>
          <button type="button" onClick={onClose} aria-label={t('Close')} className="rm-icon-btn shrink-0"><Icon icon={faXmark} /></button>
        </div>
        <div data-body className="p-4 overflow-y-auto">{children}</div>
      </div>
    </div>, document.body);
}

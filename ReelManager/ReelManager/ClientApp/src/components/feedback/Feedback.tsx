import React from 'react';
import { faCircleCheck, faCircleExclamation, faCircleInfo, faXmark } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { useAppStore } from '@/stores/authStore';
import { useT } from '@/locales/i18n';

export function EmptyState({ title, description, action }: { title: string; description?: string; action?: React.ReactNode }) {
  return (
    <div className="py-12 text-center flex flex-col items-center justify-center gap-1">
      <div className="text-sm">{title}</div>
      {description && <div className="text-xs max-w-md" style={{ color: 'var(--rm-muted)' }}>{description}</div>}
      {action && <div className="mt-2">{action}</div>}
    </div>
  );
}

export function LoadingState({ label }: { label?: string }) {
  const t = useT();
  return (
    <div role="status" className="py-12 text-center text-sm" style={{ color: 'var(--rm-muted)' }}>
      {label ?? t('Loading…')}
    </div>
  );
}

export function ToastHost() {
  const t = useT();
  const { toasts, removeToast } = useAppStore();
  return (
    <div role="status" aria-live="polite" className="fixed bottom-4 right-4 z-[60] flex flex-col gap-2 max-w-sm w-full px-4 sm:px-0">
      {toasts.map((item) => (
        <div
          key={item.id}
          className="rm-card px-4 py-3 flex items-start gap-3 text-sm"
          style={{ boxShadow: 'var(--rm-shadow-lg)' }}
        >
          {item.kind === 'error' ? <Icon icon={faCircleExclamation} className="shrink-0 mt-0.5" color="var(--rm-danger)" /> :
           item.kind === 'success' ? <Icon icon={faCircleCheck} className="shrink-0 mt-0.5" color="var(--rm-primary)" /> :
           <Icon icon={faCircleInfo} className="shrink-0 mt-0.5" color="var(--rm-focus)" />}
          <span className="flex-1">{item.message}</span>
          <button type="button" onClick={() => removeToast(item.id)} aria-label={t('Dismiss')}>
            <Icon icon={faXmark} color="var(--rm-muted)" />
          </button>
        </div>
      ))}
    </div>
  );
}

/** Keeps one broken page from blanking the whole application. */
export class ErrorBoundary extends React.Component<{ children: React.ReactNode; message: string; retry: string }, { failed: boolean }> {
  state = { failed: false };
  static getDerivedStateFromError() { return { failed: true }; }
  render() {
    if (!this.state.failed) return this.props.children;
    return <div role="alert" className="py-16 text-center space-y-4"><p>{this.props.message}</p>
      <button type="button" className="rm-btn rm-btn-primary" onClick={() => window.location.reload()}>{this.props.retry}</button></div>;
  }
}

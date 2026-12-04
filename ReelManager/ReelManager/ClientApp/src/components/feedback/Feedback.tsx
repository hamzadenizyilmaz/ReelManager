import React from 'react';
import { X, AlertCircle, CheckCircle2, Info, Inbox } from 'lucide-react';
import { useAppStore } from '@/stores/authStore';

export function EmptyState({ title, description, action }: { title: string; description?: string; action?: React.ReactNode }) {
  return (
    <div className="py-12 text-center flex flex-col items-center justify-center gap-2">
      <div className="p-3 rounded-full" style={{ background: 'var(--rm-hover)', color: 'var(--rm-muted)' }}>
        <Inbox className="w-6 h-6" />
      </div>
      <div className="font-semibold text-sm">{title}</div>
      {description && <div className="text-xs max-w-md" style={{ color: 'var(--rm-muted)' }}>{description}</div>}
      {action && <div className="mt-2">{action}</div>}
    </div>
  );
}

export function LoadingState({ label = 'Loading...' }: { label?: string }) {
  return (
    <div className="py-12 text-center text-sm" style={{ color: 'var(--rm-muted)' }}>
      {label}
    </div>
  );
}

export function PermissionGuard({ permission, children }: { permission: string; children: React.ReactNode }) {
  const can = useAppStore((s) => s.can);
  if (!can(permission)) return null;
  return <>{children}</>;
}

export function ToastHost() {
  const { toasts, removeToast } = useAppStore();
  if (toasts.length === 0) return null;
  return (
    <div className="fixed bottom-4 right-4 z-[60] flex flex-col gap-2 max-w-sm w-full px-4 sm:px-0">
      {toasts.map((t) => (
        <div
          key={t.id}
          className="rm-card px-4 py-3 flex items-start gap-3 text-sm"
          style={{
            borderLeft: `4px solid ${t.kind === 'error' ? 'var(--rm-danger)' : t.kind === 'success' ? 'var(--rm-primary)' : 'var(--rm-focus)'}`
          }}
        >
          {t.kind === 'error' ? <AlertCircle className="w-4 h-4 shrink-0 mt-0.5" style={{ color: 'var(--rm-danger)' }} /> :
           t.kind === 'success' ? <CheckCircle2 className="w-4 h-4 shrink-0 mt-0.5" style={{ color: 'var(--rm-primary)' }} /> :
           <Info className="w-4 h-4 shrink-0 mt-0.5" style={{ color: 'var(--rm-focus)' }} />}
          <span className="flex-1">{t.message}</span>
          <button type="button" onClick={() => removeToast(t.id)} aria-label="Dismiss">
            <X className="w-4 h-4" style={{ color: 'var(--rm-muted)' }} />
          </button>
        </div>
      ))}
    </div>
  );
}

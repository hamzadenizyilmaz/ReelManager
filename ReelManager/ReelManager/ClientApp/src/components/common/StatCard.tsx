import React from 'react';

export function StatCard({
  label,
  value,
  sublabel,
  tone = 'neutral',
  icon,
  onClick
}: {
  label: string;
  value: string | number;
  sublabel?: string;
  tone?: 'neutral' | 'success' | 'warning' | 'danger';
  icon?: React.ReactNode;
  onClick?: () => void;
}) {
  const badgeColors = {
    neutral: { fg: 'var(--rm-muted)', bg: 'var(--rm-hover)' },
    success: { fg: 'var(--rm-badge-success-fg)', bg: 'var(--rm-badge-success-bg)' },
    warning: { fg: 'var(--rm-badge-warn-fg)', bg: 'var(--rm-badge-warn-bg)' },
    danger: { fg: 'var(--rm-badge-danger-fg)', bg: 'var(--rm-badge-danger-bg)' }
  }[tone];

  return (
    <div
      onClick={onClick}
      className={`rm-card p-5 flex flex-col justify-between min-h-[132px] ${onClick ? 'cursor-pointer hover:opacity-95' : ''}`}
    >
      <div className="flex items-center justify-between gap-2">
        <span className="text-xs font-bold uppercase tracking-wider font-heading" style={{ color: 'var(--rm-muted)' }}>
          {label}
        </span>
        {icon && (
          <span className="p-2 rounded-lg" style={{ background: badgeColors.bg, color: badgeColors.fg }}>
            {icon}
          </span>
        )}
      </div>
      <div className="mt-3">
        <div className="text-3xl font-extrabold font-heading tabular-nums tracking-tight">{value}</div>
        {sublabel && (
          <div className="text-xs mt-1 font-medium" style={{ color: badgeColors.fg }}>
            {sublabel}
          </div>
        )}
      </div>
    </div>
  );
}

export function Badge({
  children,
  tone = 'neutral'
}: {
  children: React.ReactNode;
  tone?: 'neutral' | 'success' | 'warning' | 'danger';
}) {
  const styles = {
    neutral: { color: 'var(--rm-ink)', background: 'var(--rm-hover)' },
    success: { color: 'var(--rm-badge-success-fg)', background: 'var(--rm-badge-success-bg)' },
    warning: { color: 'var(--rm-badge-warn-fg)', background: 'var(--rm-badge-warn-bg)' },
    danger: { color: 'var(--rm-badge-danger-fg)', background: 'var(--rm-badge-danger-bg)' }
  }[tone];

  return (
    <span className="inline-flex items-center px-2.5 py-0.5 rounded-full text-xs font-semibold" style={styles}>
      {children}
    </span>
  );
}

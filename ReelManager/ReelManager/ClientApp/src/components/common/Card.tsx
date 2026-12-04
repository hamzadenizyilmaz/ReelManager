import React from 'react';

export function Card({
  title,
  subtitle,
  actions,
  children,
  className = ''
}: {
  title?: string;
  subtitle?: string;
  actions?: React.ReactNode;
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={`rm-card ${className}`}>
      {(title || actions) && (
        <div className="flex flex-wrap items-center justify-between gap-3 px-5 pt-4 pb-3 border-b" style={{ borderColor: 'var(--rm-line)' }}>
          <div>
            {title && <h2 className="text-base font-semibold font-heading">{title}</h2>}
            {subtitle && <p className="text-xs mt-0.5" style={{ color: 'var(--rm-muted)' }}>{subtitle}</p>}
          </div>
          {actions && <div className="flex items-center gap-2">{actions}</div>}
        </div>
      )}
      <div className="p-5">{children}</div>
    </div>
  );
}

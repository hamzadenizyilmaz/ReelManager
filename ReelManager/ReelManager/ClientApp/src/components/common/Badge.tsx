import React from 'react';

const TONES = {
  neutral: { color: 'var(--rm-ink)', background: 'var(--rm-hover)' },
  success: { color: 'var(--rm-badge-success-fg)', background: 'var(--rm-badge-success-bg)' },
  warning: { color: 'var(--rm-badge-warn-fg)', background: 'var(--rm-badge-warn-bg)' },
  danger: { color: 'var(--rm-badge-danger-fg)', background: 'var(--rm-badge-danger-bg)' }
};

export function Badge({ children, tone = 'neutral' }: { children: React.ReactNode; tone?: keyof typeof TONES }) {
  return <span className="inline-block px-1.5 py-0.5 rounded-[3px] text-xs font-medium" style={TONES[tone]}>{children}</span>;
}

import React, { useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Lock, Mail, Eye, EyeOff, ShieldCheck } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { AuthUser, useAppStore } from '@/stores/authStore';

export default function LoginPage() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const { setUser, pushToast } = useAppStore();

  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [totpCode, setTotpCode] = useState('');
  const [mfaRequired, setMfaRequired] = useState(false);
  const [showPassword, setShowPassword] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const onSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true);
    setError(null);
    try {
      const res = await api.post<{ authenticated: boolean; mfaRequired: boolean; user: AuthUser | null }>('/api/auth/login', {
        identifier,
        password,
        totpCode: mfaRequired ? totpCode : undefined,
        clientType: 'web'
      });

      if (res.mfaRequired) {
        setMfaRequired(true);
        pushToast('info', 'Enter your 6-digit authenticator code.');
      } else if (res.authenticated && res.user) {
        setUser(res.user);
        navigate('/dashboard', { replace: true });
      }
    } catch (err) {
      setError(err instanceof ApiError ? err.message : 'Authentication failed.');
    } finally {
      setBusy(false);
    }
  };

  return (
    <div className="min-h-screen flex items-center justify-center p-4" style={{ background: 'var(--rm-bg)' }}>
      <div
        className="rm-card w-full max-w-[440px] p-8"
        style={{ borderRadius: '18px', boxShadow: 'var(--rm-shadow-lg)' }}
      >
        <div className="flex items-center gap-3 mb-6">
          <div className="w-10 h-10 rounded-xl flex items-center justify-center text-white font-heading font-extrabold" style={{ background: 'var(--rm-primary)' }}>
            RM
          </div>
          <div>
            <h1 className="text-xl font-bold font-heading">{t('auth.signInTitle')}</h1>
            <p className="text-xs" style={{ color: 'var(--rm-muted)' }}>{t('auth.signInSubtitle')}</p>
          </div>
        </div>

        {error && (
          <div className="mb-4 p-3 rounded-lg text-sm" style={{ background: 'var(--rm-badge-danger-bg)', color: 'var(--rm-badge-danger-fg)' }}>
            {error}
          </div>
        )}

        <form onSubmit={onSubmit} className="space-y-4">
          <div>
            <label className="block text-xs font-semibold mb-1.5">{t('auth.identifier')}</label>
            <div className="relative">
              <Mail className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--rm-muted)' }} />
              <input
                className="rm-input !pl-10 !py-3"
                value={identifier}
                onChange={(e) => setIdentifier(e.target.value)}
                autoComplete="username"
                required
              />
            </div>
          </div>

          <div>
            <label className="block text-xs font-semibold mb-1.5">{t('auth.password')}</label>
            <div className="relative">
              <Lock className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--rm-muted)' }} />
              <input
                className="rm-input !pl-10 !pr-10 !py-3"
                type={showPassword ? 'text' : 'password'}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                autoComplete="current-password"
                required
              />
              <button
                type="button"
                onClick={() => setShowPassword((s) => !s)}
                aria-label="Toggle password visibility"
                className="absolute right-3 top-1/2 -translate-y-1/2"
                style={{ color: 'var(--rm-muted)' }}
              >
                {showPassword ? <EyeOff className="w-4 h-4" /> : <Eye className="w-4 h-4" />}
              </button>
            </div>
          </div>

          {mfaRequired && (
            <div>
              <label className="block text-xs font-semibold mb-1.5">{t('auth.totpCode')}</label>
              <div className="relative">
                <ShieldCheck className="w-4 h-4 absolute left-3.5 top-1/2 -translate-y-1/2" style={{ color: 'var(--rm-primary)' }} />
                <input
                  className="rm-input !pl-10 !py-3 font-mono tracking-widest"
                  value={totpCode}
                  onChange={(e) => setTotpCode(e.target.value)}
                  placeholder="000000"
                  required
                />
              </div>
            </div>
          )}

          <button type="submit" className="rm-btn rm-btn-primary w-full !py-3 text-sm mt-2" disabled={busy}>
            {busy ? t('auth.signingIn') : t('auth.signIn')}
          </button>
        </form>

        <div className="mt-6 pt-4 border-t text-center text-xs" style={{ borderColor: 'var(--rm-line)', color: 'var(--rm-muted)' }}>
          Secured with HttpOnly Session Cookies &amp; RBAC • AGPL-3.0
        </div>
      </div>
    </div>
  );
}

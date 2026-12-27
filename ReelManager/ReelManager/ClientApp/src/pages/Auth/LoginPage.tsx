import React, { useEffect, useState } from 'react';
import { Navigate, useNavigate } from 'react-router-dom';
import { faEye, faEyeSlash, faGlobe } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe } from '@/services/api';
import { AuthUser, useAppStore } from '@/stores/authStore';
import { setLanguage, useT } from '@/locales/i18n';

export default function LoginPage() {
  const t = useT();
  const navigate = useNavigate();
  const { user, installed, setUser, pushToast } = useAppStore();
  const [mode, setMode] = useState<'login' | 'request' | 'reset'>('login');
  const [identifier, setIdentifier] = useState('');
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [mfa, setMfa] = useState(false);
  const [visible, setVisible] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  useEffect(() => { document.title = t('Sign in') + ' · ReelManager'; }, [t]);
  if (installed === false) return <Navigate to="/install" replace />;
  if (user) return <Navigate to="/" replace />;

  const change = (next: typeof mode) => { setMode(next); setError(''); setPassword(''); setCode(''); setMfa(false); };
  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (busy) return;
    setBusy(true); setError('');
    try {
      if (mode === 'request') {
        await api.post('/api/auth/forgot-password', { email: identifier.trim() });
        change('reset');
        pushToast('info', t('If the account exists, a code is on its way by email.'));
      } else if (mode === 'reset') {
        await api.post('/api/auth/reset-password', { token: code.trim(), newPassword: password });
        change('login');
        pushToast('success', t('Password changed. Sign in again.'));
      } else {
        const totp = /^\d{6}$/.test(code.trim());
        const result = await api.post<{ mfaRequired: boolean; user: AuthUser | null }>('/api/auth/login', { identifier: identifier.trim(), password, clientType: 'web', totpCode: mfa && totp ? code.trim() : undefined, recoveryCode: mfa && !totp ? code.trim() : undefined });
        if (result.mfaRequired) setMfa(true);
        else if (result.user) { setUser(result.user); navigate('/', { replace: true }); }
      }
    } catch (e) { setError(describe(e)); } finally { setBusy(false); }
  };
  const secret = (label: string, autoComplete: string, minLength?: number) => <div><label className="rm-label" htmlFor="password">{label}</label><div className="relative">
    <input id="password" className="rm-input !pr-11" type={visible ? 'text' : 'password'} value={password} onChange={e => setPassword(e.target.value)} autoComplete={autoComplete} minLength={minLength} required />
    <button type="button" onClick={() => setVisible(v => !v)} aria-label={visible ? t('Hide password') : t('Show password')} className="absolute right-1.5 top-1/2 -translate-y-1/2 p-2">{visible ? <Icon icon={faEyeSlash} /> : <Icon icon={faEye} />}</button></div></div>;
  return <main className="min-h-screen flex items-center justify-center p-4" style={{ background: 'var(--rm-bg)' }}>
    <div className="rm-card w-full max-w-[380px] p-6">
      <div className="flex items-center justify-between gap-3 mb-6">
        <h1 className="text-lg font-semibold flex items-center gap-2.5"><img src="/logo.svg" alt="" className="w-7 h-7" />{mode === 'login' ? t('Sign in to ReelManager') : t('Reset password')}</h1>
        <button type="button" className="rm-btn rm-btn-secondary rm-btn-small" onClick={() => setLanguage(document.documentElement.lang === 'tr' ? 'en' : 'tr')}><Icon icon={faGlobe} /><span className="sr-only">{t('Change language')}</span>{document.documentElement.lang.toUpperCase()}</button>
      </div>
      <form onSubmit={submit} className="space-y-4">
        {mode !== 'reset' && <label className="block"><span className="rm-label">{mode === 'login' ? t('Email or username') : t('Email')}</span><input className="rm-input" type={mode === 'login' ? 'text' : 'email'} value={identifier} onChange={e => setIdentifier(e.target.value)} autoComplete="username" autoFocus required maxLength={191} /></label>}
        {mode === 'login' && secret(t('Password'), 'current-password')}
        {(mfa || mode === 'reset') && <label className="block"><span className="rm-label">{mfa ? t('Code from the app, or a recovery code') : t('Code from the email')}</span><input className="rm-input font-mono" value={code} onChange={e => setCode(e.target.value)} autoComplete="one-time-code" autoFocus required maxLength={191} /></label>}
        {mode === 'reset' && secret(t('New password'), 'new-password', 10)}
        {error && <p role="alert" className="rm-alert">{error}</p>}
        <button type="submit" className="rm-btn rm-btn-primary w-full" disabled={busy}>{busy ? t('Working…') : mode === 'login' ? t('Sign in') : mode === 'request' ? t('Send code') : t('Change password')}</button>
        <button type="button" className="rm-link text-sm" onClick={() => change(mode === 'login' ? 'request' : 'login')}>{mode === 'login' ? t('Forgot password?') : t('Back to sign-in')}</button>
      </form>
    </div>
  </main>;
}

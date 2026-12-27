import React, { useState } from 'react';
import { api, describe } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { useT } from '@/locales/i18n';

export function ChangePassword() {
  const t = useT();
  const { setUser, pushToast, logout } = useAppStore();
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const submit = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault();
    if (busy) return;
    const values = new FormData(event.currentTarget);
    if (values.get('newPassword') !== values.get('repeat')) { setError(t('The new passwords do not match.')); return; }
    setBusy(true); setError('');
    try {
      await api.post('/api/account/security/change-password', { currentPassword: values.get('currentPassword'), newPassword: values.get('newPassword') });
      setUser(null);
      pushToast('success', t('Password changed. Sign in again.'));
    } catch (e) { setError(describe(e)); } finally { setBusy(false); }
  };
  const field = (name: string, label: string, autoComplete: string, minLength?: number) => <label className="block"><span className="rm-label">{label}</span><input className="rm-input" type="password" name={name} autoComplete={autoComplete} minLength={minLength} required /></label>;
  return <main className="min-h-screen grid place-items-center p-4">
    <form className="rm-card w-full max-w-md p-6 space-y-4" onSubmit={submit}>
      <h1 className="text-xl font-bold">{t('Replace your temporary password')}</h1>
      <p className="text-sm">{t('Use at least 10 characters with upper and lower case letters and a digit.')}</p>
      {field('currentPassword', t('Temporary password'), 'current-password')}{field('newPassword', t('New password'), 'new-password', 10)}{field('repeat', t('Repeat new password'), 'new-password')}
      {error && <p role="alert" className="rm-alert">{error}</p>}
      <div className="flex gap-2"><button className="rm-btn rm-btn-primary" disabled={busy}>{t('Change password')}</button>
        <button type="button" className="rm-btn rm-btn-secondary" onClick={() => logout().catch(e => setError(describe(e)))}>{t('Sign out')}</button></div>
    </form>
  </main>;
}

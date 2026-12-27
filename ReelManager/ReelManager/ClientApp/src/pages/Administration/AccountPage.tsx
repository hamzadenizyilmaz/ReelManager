import { useState } from 'react';
import { api, describe, InputError } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader } from '@/components/common/UI';

interface Session { sessionId: string; clientType: string; deviceName?: string; ipAddress?: string; userAgent?: string; createdAt: string; lastActivityAt: string; isCurrent: boolean }
interface Setup { secretKey: string; otpAuthUri: string; qrPng: string; recoveryCodes: string[] }
export default function AccountPage() {
  const t = useT();
  const { user, setUser, pushToast } = useAppStore();
  const sessions = useLoad<Session[]>('/api/account/sessions');
  const [dialog, setDialog] = useState<'profile' | 'password' | 'enable' | 'disable' | null>(null);
  const [setup, setSetup] = useState<Setup | null>(null);
  if (!user) return null;
  const begin = async () => { try { setSetup(await api.post<Setup>('/api/auth/mfa/setup')); setDialog('enable'); } catch (e) { pushToast('error', describe(e)); } };
  const end = async (s: Session) => { try { await api.delete('/api/account/sessions/' + encodeURIComponent(s.sessionId)); await sessions.reload(); } catch (e) { pushToast('error', describe(e)); } };
  const leave = (message: string) => { setUser(null); pushToast('success', message); };
  return <div className="space-y-6">
    <PageHeader title={t('Account and security')} subtitle={`${user.username} · ${user.email} · ${user.roles.join(', ')}`} />
    <div className="grid lg:grid-cols-3 gap-6">
      <Card title={t('Profile')}><p className="text-sm mb-3">{user.firstName} {user.lastName}</p><Action onClick={() => setDialog('profile')}>{t('Edit')}</Action></Card>
      <Card title={t('Password')}><p className="text-sm mb-3">{t('A change signs you out on every device.')}</p><Action onClick={() => setDialog('password')}>{t('Change password')}</Action></Card>
      <Card title={t('Two-step verification')}><p className="text-sm mb-3"><Badge tone={user.mfaEnabled ? 'success' : 'warning'}>{user.mfaEnabled ? t('On') : t('Off')}</Badge></p>{user.mfaEnabled ? <Action danger onClick={() => setDialog('disable')}>{t('Turn off')}</Action> : <Action onClick={() => void begin()}>{t('Set up')}</Action>}</Card>
    </div>
    <Card title={t('Your sessions')}><DataTable caption={t('Your sessions')} rows={sessions.data} loading={sessions.loading} error={sessions.error} retry={sessions.reload} rowKey={s => s.sessionId} columns={[{ label: t('Client'), value: s => <>{t(s.clientType)}{s.deviceName ? ' · ' + s.deviceName : ''} {s.isCurrent && <Badge tone="success">{t('This session')}</Badge>}<span className="block text-xs break-all" style={{ color: 'var(--rm-muted)' }}>{s.userAgent}</span></> }, { label: t('Address'), mono: true, value: s => s.ipAddress }, { label: t('Signed in'), value: s => format.time(s.createdAt) }, { label: t('Last renewed'), value: s => format.time(s.lastActivityAt) }]} actions={s => !s.isCurrent && <Action onClick={() => void end(s)}>{t('End session')}</Action>} /></Card>
    <FormDialog open={dialog === 'profile'} title={t('Profile')} submit={t('Save')} initial={user} onClose={() => setDialog(null)} fields={[{ name: 'firstName', label: t('First name'), required: true }, { name: 'lastName', label: t('Last name'), required: true }]} onSubmit={async v => { await api.put('/api/account/profile', { ...v, language: user.language, theme: user.theme }); setUser({ ...user, firstName: v.firstName, lastName: v.lastName }); pushToast('success', t('Saved.')); }} />
    <FormDialog open={dialog === 'password'} title={t('Change password')} submit={t('Change password')} onClose={() => setDialog(null)} fields={[{ name: 'currentPassword', label: t('Current password'), type: 'password', required: true, autoComplete: 'current-password', wide: true }, { name: 'newPassword', label: t('New password'), type: 'password', required: true, minLength: 10, autoComplete: 'new-password' }, { name: 'repeat', label: t('Repeat new password'), type: 'password', required: true, autoComplete: 'new-password' }]}
      onSubmit={async ({ repeat, ...v }) => { if (repeat !== v.newPassword) throw new InputError(t('The new passwords do not match.')); await api.post('/api/account/security/change-password', v); leave(t('Password changed. Sign in again.')); }} />
    <FormDialog open={dialog === 'enable'} title={t('Set up two-step verification')} submit={t('Turn on')} onClose={() => { setDialog(null); setSetup(null); }} fields={[{ name: 'code', label: t('Six-digit code from the app'), required: true, mono: true, autoComplete: 'one-time-code', maxLength: 6, minLength: 6, wide: true }]}
      onSubmit={async v => { await api.post('/api/auth/mfa/verify', v); setUser({ ...user, mfaEnabled: true }); pushToast('success', t('Two-step verification is on.')); }}>
      {setup && <div className="space-y-4 text-sm"><p>{t('Scan the code with an authenticator app, or enter the key by hand.')}</p><img src={'data:image/png;base64,' + setup.qrPng} alt={t('QR code for the authenticator app')} className="w-44 h-44 bg-white" /><p className="font-mono text-xs break-all">{setup.secretKey}</p>
        <div className="rm-note"><strong>{t('Recovery codes')}</strong><p>{t('Each code works once if you lose the device. They are not shown again.')}</p><ul className="font-mono text-xs mt-2 grid sm:grid-cols-2 gap-1">{setup.recoveryCodes.map(c => <li key={c}>{c}</li>)}</ul></div></div>}</FormDialog>
    <FormDialog open={dialog === 'disable'} title={t('Turn off two-step verification?')} submit={t('Turn off')} danger onClose={() => setDialog(null)} fields={[{ name: 'currentPassword', label: t('Current password'), type: 'password', required: true, autoComplete: 'current-password', wide: true }]} onSubmit={async v => { await api.post('/api/auth/mfa/disable', v); leave(t('Two-step verification is off. Sign in again.')); }}><p>{t('Your account is then protected by the password alone. All sessions end.')}</p></FormDialog>
  </div>;
}

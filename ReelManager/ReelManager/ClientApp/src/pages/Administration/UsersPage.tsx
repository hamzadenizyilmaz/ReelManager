import { useState } from 'react';
import { faPlus } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { format, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader, type Field } from '@/components/common/UI';

interface User { id: number; username: string; email: string; firstName: string; lastName: string; isActive: boolean; isLockedOut: boolean; mfaEnabled: boolean; mustChangePassword: boolean; lastLoginAt?: string; roles?: string; roleId?: number }
type Kind = 'edit' | 'role' | 'password' | 'mfa' | 'active' | 'sessions';

export default function UsersPage() {
  const t = useT();
  const { user: me, can, pushToast } = useAppStore();
  const list = useLoad<User[]>('/api/users');
  const roles = useLoad<{ id: number; name: string }[]>(can('roles.manage') ? '/api/roles' : null).data ?? [];
  const [creating, setCreating] = useState(false);
  const [dialog, setDialog] = useState<{ kind: Kind; user: User } | null>(null);
  const root = me?.roles.includes('SuperAdmin'), user = dialog?.user;
  const done = async (work: Promise<unknown>, message = t('Saved.')) => { await work; pushToast('success', message); await list.reload(); };
  const profile: Field[] = [{ name: 'firstName', label: t('First name'), required: true }, { name: 'lastName', label: t('Last name'), required: true }, { name: 'email', label: t('Email'), type: 'email', required: true }];
  const temporary: Field = { name: 'password', label: t('Temporary password'), type: 'password', required: true, minLength: 10, autoComplete: 'new-password', hint: t('Must be changed at the next sign-in.') };
  const is = (kind: Kind) => dialog?.kind === kind;
  return <div className="space-y-6">
    <PageHeader title={t('Users')} actions={can('roles.manage') && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setCreating(true)}><Icon icon={faPlus} /> {t('New user')}</button>} />
    <Card><DataTable caption={t('Users')} rows={list.data} loading={list.loading} error={list.error} retry={list.reload} rowKey={u => u.id}
      columns={[{ label: t('User'), value: u => <><span className="font-semibold">{u.username}</span><span className="block text-xs" style={{ color: 'var(--rm-muted)' }}>{u.firstName} {u.lastName} · {u.email}</span></> }, { label: t('Role'), value: u => u.roles }, { label: t('Last sign-in'), value: u => u.lastLoginAt && format.time(u.lastLoginAt) },
        { label: t('Status'), value: u => <div className="flex flex-wrap gap-1"><Badge tone={u.isActive ? 'success' : 'neutral'}>{u.isActive ? t('Active') : t('Inactive')}</Badge>{u.isLockedOut && <Badge tone="danger">{t('Locked')}</Badge>}{u.mfaEnabled && <Badge>{t('Two-step')}</Badge>}{u.mustChangePassword && <Badge tone="warning">{t('Temporary password')}</Badge>}</div> }]}
      actions={u => { const own = u.id === me?.id, protectedUser = !root && !!u.roles?.includes('SuperAdmin'); return protectedUser ? null : <>
        <Action onClick={() => setDialog({ kind: 'edit', user: u })}>{t('Edit')}</Action>
        {u.isLockedOut && <Action onClick={() => { void done(api.post(`/api/users/${u.id}/unlock`), t('Account unlocked.')).catch(e => pushToast('error', e.message)); }}>{t('Unlock')}</Action>}
        {root && !own && !u.roles?.includes('SuperAdmin') && <Action onClick={() => setDialog({ kind: 'role', user: u })}>{t('Change role')}</Action>}
        {!own && <><Action onClick={() => setDialog({ kind: 'password', user: u })}>{t('Reset password')}</Action>{u.mfaEnabled && <Action onClick={() => setDialog({ kind: 'mfa', user: u })}>{t('Reset two-step')}</Action>}<Action onClick={() => setDialog({ kind: 'sessions', user: u })}>{t('End sessions')}</Action><Action danger={u.isActive} onClick={() => setDialog({ kind: 'active', user: u })}>{u.isActive ? t('Deactivate') : t('Activate')}</Action></>}
      </>; }} /></Card>
    <FormDialog open={creating} title={t('New user')} submit={t('Create')} onClose={() => setCreating(false)}
      fields={[{ name: 'username', label: t('Username'), required: true }, ...profile, { name: 'roleName', label: t('Role'), type: 'select', required: true, options: roles.filter(r => root || r.name !== 'SuperAdmin').map(r => ({ value: r.name, label: r.name })) }, temporary]}
      onSubmit={v => done(api.post('/api/users', { ...v, mustChangePassword: true }), t('User created.'))} />
    <FormDialog open={is('edit')} title={t('Edit {{name}}', { name: user?.username ?? '' })} submit={t('Save')} fields={profile} initial={user} onClose={() => setDialog(null)} onSubmit={v => done(api.put('/api/users/' + user!.id, v))} />
    <FormDialog open={is('role')} title={t('Role of {{name}}', { name: user?.username ?? '' })} submit={t('Change role')} onClose={() => setDialog(null)} fields={[{ name: 'roleId', label: t('Role'), type: 'select', required: true, wide: true, options: roles.filter(r => r.name !== 'SuperAdmin' && r.id !== user?.roleId).map(r => ({ value: r.id, label: r.name })) }]}
      onSubmit={v => done(api.put(`/api/users/${user!.id}/role`, { roleId: Number(v.roleId), previousRoleId: user!.roleId ?? null }))}><p className="text-sm">{t('The user is signed out and their API keys are disabled.')}</p></FormDialog>
    <FormDialog open={is('password')} title={t('Reset password of {{name}}', { name: user?.username ?? '' })} submit={t('Set password')} fields={[{ ...temporary, wide: true }]} onClose={() => setDialog(null)} onSubmit={v => done(api.post(`/api/users/${user!.id}/password`, v))}><p className="text-sm">{t('All sessions of the user end. Pass the password on securely.')}</p></FormDialog>
    <FormDialog open={is('mfa')} title={t('Reset two-step verification of {{name}}', { name: user?.username ?? '' })} submit={t('Remove two-step verification')} danger onClose={() => setDialog(null)} onSubmit={() => done(api.post(`/api/users/${user!.id}/mfa/reset`))}><p>{t('Confirm the identity of the user first. The account is protected by its password alone until it is set up again.')}</p></FormDialog>
    <FormDialog open={is('sessions')} title={t('End sessions of {{name}}?', { name: user?.username ?? '' })} submit={t('End sessions')} onClose={() => setDialog(null)} onSubmit={() => done(api.delete(`/api/users/${user!.id}/sessions`))}><p>{t('The user must sign in again on every device.')}</p></FormDialog>
    <FormDialog open={is('active')} title={user?.isActive ? t('Deactivate {{name}}?', { name: user.username }) : t('Activate {{name}}?', { name: user?.username ?? '' })} submit={user?.isActive ? t('Deactivate') : t('Activate')} danger={user?.isActive} onClose={() => setDialog(null)} onSubmit={() => done(api.put(`/api/users/${user!.id}/active`, { isActive: !user!.isActive }))}>
      <p>{user?.isActive ? t('The user is signed out at once and API keys stop working. History is kept.') : t('The user can sign in again. API keys stay disabled.')}</p></FormDialog>
  </div>;
}

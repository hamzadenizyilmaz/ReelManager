import { useState } from 'react';
import { api } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { k, useT } from '@/locales/i18n';
import { Action, Badge, Card, DataTable, FormDialog, PageHeader, type Field } from '@/components/common/UI';

interface Setting { section: string; key: string; value: string; isSecret: boolean; requiresRestart: boolean; editable: boolean }
type Meta = [label: string, type: 'text' | 'number' | 'checkbox' | 'password' | string[], min?: number, max?: number];
const GROUPS: [title: string, items: Record<string, Meta>][] = [
  [k('General'), { 'Application:Name': [k('Application name'), 'text'], 'Application:DefaultLanguage': [k('Default language'), ['en', 'tr']], 'Application:DefaultCurrency': [k('Default currency'), 'text'], 'Database:CommandTimeout': [k('Database timeout (seconds)'), 'number', 5, 600], 'Reporting:MaximumExportRows': [k('Largest export (rows)'), 'number', 100, 1000000], 'Updates:Enabled': [k('Check GitHub for updates'), 'checkbox'] }],
  [k('Inventory'), { 'Inventory:DefaultAllocationStrategy': [k('Pick order'), ['FEFO', 'FIFO']], 'Inventory:ExpirationWarningDays': [k('Expiry warning (days)'), 'number', 1, 365], 'Inventory:EnableLowStockNotifications': [k('Low stock notifications'), 'checkbox'], 'Inventory:EnableExpirationNotifications': [k('Expiry notifications'), 'checkbox'] }],
  [k('Security'), { 'Security:MaximumLoginAttempts': [k('Failed sign-ins before lock'), 'number', 3, 20], 'Security:LockoutMinutes': [k('Lock duration (minutes)'), 'number', 1, 1440], 'Security:PasswordPolicy:MinimumLength': [k('Minimum password length'), 'number', 10, 128], 'Security:PasswordPolicy:RequireSpecialCharacter': [k('Require a special character'), 'checkbox'], 'Authentication:Cookie:ExpirationMinutes': [k('Sign out after inactivity (minutes)'), 'number', 15, 43200], 'BackgroundServices:AuditRetentionDays': [k('Keep audit log (days, 0 = forever)'), 'number', 0, 3650] }],
  [k('Backup'), { 'Backup:ScheduledBackup': [k('Daily backup'), 'checkbox'], 'Backup:ScheduledHourUtc': [k('Hour (UTC)'), 'number', 0, 23], 'Backup:RetentionDays': [k('Keep scheduled backups (days)'), 'number', 1, 3650] }],
  [k('Email'), { 'Smtp:Enabled': [k('Send email'), 'checkbox'], 'Smtp:Host': [k('SMTP server'), 'text'], 'Smtp:Port': [k('Port'), 'number', 1, 65535], 'Smtp:Username': [k('Username'), 'text'], 'Smtp:Password': [k('Password'), 'password'], 'Smtp:SenderAddress': [k('Sender address'), 'text'], 'Smtp:SenderName': [k('Sender name'), 'text'] }]
];
const on = (v: string) => v.toLowerCase() === 'true';

export default function SettingsPage() {
  const t = useT();
  const pushToast = useAppStore(s => s.pushToast);
  const list = useLoad<Setting[]>('/api/settings');
  const [group, setGroup] = useState<number | null>(null);
  const [advanced, setAdvanced] = useState(false);
  const value = (key: string) => list.data?.find(s => s.key === key);
  const current = group === null ? null : GROUPS[group];
  const known = new Set(GROUPS.flatMap(([, items]) => Object.keys(items)));
  const fields: Field[] = current ? Object.entries(current[1]).map(([key, [label, type, min, max]]) => Array.isArray(type) ? { name: key, label: t(label), type: 'select', required: true, options: type.map(v => ({ value: v, label: t(v) })) }
    : { name: key, label: t(label), type, min, max, required: type === 'number', hint: type === 'password' ? t('Leave blank to keep the stored password.') : undefined, autoComplete: 'off' }) : [];
  return <div className="space-y-6">
    <PageHeader title={t('Settings')} subtitle={t('Changes apply at once and are recorded in the audit log.')} />
    {list.error || !list.data ? <Card><DataTable caption={t('Settings')} rows={null} columns={[]} rowKey={() => 0} error={list.error} retry={list.reload} /></Card> : <>
      <div className="grid lg:grid-cols-2 gap-6">{GROUPS.map(([title, items], i) => <Card key={title} title={t(title)} actions={<Action onClick={() => setGroup(i)}>{t('Edit')}</Action>}>
        <dl className="space-y-2 text-sm">{Object.entries(items).map(([key, [label, type]]) => { const s = value(key); return <div key={key} className="flex justify-between gap-4"><dt style={{ color: 'var(--rm-muted)' }}>{t(label)}</dt><dd className="font-semibold text-right break-all">{type === 'checkbox' ? <Badge tone={on(s?.value ?? '') ? 'success' : 'neutral'}>{on(s?.value ?? '') ? t('On') : t('Off')}</Badge> : Array.isArray(type) ? t(s?.value ?? '') : s?.value || '–'}</dd></div>; })}</dl></Card>)}</div>
      <Card title={t('File settings')} subtitle={t('Server, connection and storage settings are read from appsettings.json on the server.')} actions={<Action onClick={() => setAdvanced(a => !a)}>{advanced ? t('Hide') : t('Show')}</Action>}>
        {advanced && <DataTable caption={t('File settings')} rows={list.data.filter(s => !known.has(s.key))} rowKey={s => s.key} columns={[{ label: t('Key'), mono: true, value: s => s.key }, { label: t('Value'), value: s => <span className="break-all">{s.value || '–'}</span> }]} />}</Card></>}
    <FormDialog open={current !== null} title={current ? t(current[0]) : ''} submit={t('Save')} fields={fields} onClose={() => setGroup(null)} initial={Object.fromEntries(fields.map(f => { const s = value(f.name); return [f.name, f.type === 'checkbox' ? on(s?.value ?? '') : f.type === 'password' ? '' : s?.value ?? '']; }))}
      onSubmit={async v => {
        const changes = Object.entries(v).filter(([key, next]) => { const s = value(key); return s?.isSecret ? next !== null : typeof next === 'boolean' ? next !== on(s?.value ?? '') : String(next ?? '') !== (s?.value ?? ''); }).map(([settingKey, next]) => ({ settingKey, settingValue: String(next ?? '') }));
        if (!changes.length) return;
        await api.put('/api/settings', changes); pushToast('success', t('Settings saved.')); setTimeout(() => void list.reload(), 300);
      }} />
  </div>;
}

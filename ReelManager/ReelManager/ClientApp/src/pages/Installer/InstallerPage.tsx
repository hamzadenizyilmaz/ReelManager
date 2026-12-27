import { useEffect, useRef, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { faCircleCheck, faCircleXmark, faGlobe } from '@fortawesome/free-solid-svg-icons';
import { Icon } from '@/components/common/Icon';
import { api, describe } from '@/services/api';
import { useLoad } from '@/services/useLoad';
import { useAppStore } from '@/stores/authStore';
import { setLanguage, useT } from '@/locales/i18n';
import { FieldInput, type Field, type Values } from '@/components/dialogs/FormDialog';
import { LoadingState } from '@/components/common/UI';

interface Requirement { name: string; currentValue: string; requiredValue: string; passed: boolean }
interface Connection { success: boolean; serverVersion?: string; serverEdition?: string; databaseName?: string; hasExistingTables: boolean; isReelManagerInstalled: boolean }

export default function InstallerPage() {
  const t = useT();
  const navigate = useNavigate();
  const checkBootstrap = useAppStore(s => s.checkBootstrap);
  const status = useLoad<{ isInstalled: boolean; setupTokenHintPath?: string; version: string }>('/api/installer/status');
  const [step, setStep] = useState(0);
  const requirements = useLoad<{ allPassed: boolean; checks: Requirement[] }>(step === 1 ? '/api/installer/requirements' : null);
  const [v, setV] = useState<Values>({ host: 'localhost', database: 'ReelManager', integratedSecurity: false, encrypt: true, trustServerCertificate: false, createDatabaseIfNotExists: true, applicationName: 'ReelManager', publicUrl: window.location.origin, defaultLanguage: document.documentElement.lang, defaultCurrency: 'USD', adminUsername: 'admin' });
  const [connection, setConnection] = useState<Connection | null>(null);
  const [summary, setSummary] = useState<{ version: string; databaseName: string; adminEmail: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState('');
  const heading = useRef<HTMLHeadingElement>(null);
  const installed = status.data?.isInstalled && !summary;
  useEffect(() => { if (installed) navigate('/login', { replace: true }); }, [installed, navigate]);
  useEffect(() => { heading.current?.focus(); setError(''); }, [step]);

  const field = (f: Field) => <FieldInput key={f.name} field={f} value={v[f.name] ?? (f.type === 'checkbox' ? false : '')} onChange={value => { setV(all => ({ ...all, [f.name]: value })); if (step === 2) setConnection(null); }} />;
  const database = () => ({ host: v.host, port: v.port ? Number(v.port) : null, instanceName: v.instanceName || null, database: v.database, integratedSecurity: v.integratedSecurity, encrypt: v.encrypt, trustServerCertificate: v.trustServerCertificate, createDatabaseIfNotExists: v.createDatabaseIfNotExists, username: v.dbUser || null, password: v.dbPassword || null, setupToken: v.setupToken });
  const run = async (work: () => Promise<void>) => { if (busy) return; setBusy(true); setError(''); try { await work(); } catch (e) { setError(describe(e)); } finally { setBusy(false); } };
  const test = () => run(async () => {
    const result = await api.post<Connection>('/api/installer/database/test', database(), 60_000);
    setConnection(result);
    if (!result.success) setError(v.createDatabaseIfNotExists ? t('The database cannot be opened yet. If it does not exist, setup creates it. Otherwise check server, sign-in and certificate.') : t('No connection. Check server, sign-in, certificate and database name.'));
  });
  const install = () => run(async () => {
    const result = await api.post<{ version: string; databaseName: string; adminEmail: string }>('/api/installer/install', { setupToken: v.setupToken, acceptedLicense: v.license, database: database(), applicationName: v.applicationName, publicUrl: v.publicUrl, defaultLanguage: v.defaultLanguage, defaultTimeZone: 'UTC', defaultCurrency: v.defaultCurrency.toUpperCase(), adminFirstName: v.adminFirstName, adminLastName: v.adminLastName, adminEmail: v.adminEmail, adminUsername: v.adminUsername, adminPassword: v.adminPassword }, 600_000);
    setSummary(result); setStep(5);
  });
  const next = (event: React.FormEvent) => {
    event.preventDefault();
    if (step === 3 && v.adminPassword !== v.repeat) { setError(t('The new passwords do not match.')); return; }
    if (step === 4) void install(); else setStep(s => s + 1);
  };
  const titles = [t('Welcome'), t('System check'), t('SQL Server'), t('Application and administrator'), t('Review'), t('Done')];
  const ready = [!!v.license, !!requirements.data?.allPassed, !!connection?.success || (!!connection && v.createDatabaseIfNotExists), true, true][step];
  const facts: [string, string][] = [[t('Server'), `${v.host}${v.instanceName ? '\\' + v.instanceName : ''}${v.port ? ',' + v.port : ''}`], [t('Database'), v.database], [t('Sign-in'), v.integratedSecurity ? t('Windows account of the server process') : v.dbUser], [t('Application'), `${v.applicationName} · ${v.publicUrl}`], [t('Administrator'), `${v.adminUsername} · ${v.adminEmail}`]];

  if (status.error) return <main className="p-8 text-center" role="alert"><p>{describe(status.error)}</p><button type="button" className="rm-btn rm-btn-primary mt-4" onClick={() => void status.reload()}>{t('Try again')}</button></main>;
  if (!status.data) return <LoadingState />;
  return <main className="min-h-screen py-8 px-4 flex justify-center" style={{ background: 'var(--rm-bg)' }}><div className="w-full max-w-2xl space-y-5">
    <div className="flex items-center justify-between"><p className="font-bold">ReelManager {status.data.version}</p>
      <button type="button" className="rm-btn rm-btn-secondary rm-btn-small" onClick={() => { const l = document.documentElement.lang === 'tr' ? 'en' : 'tr'; setLanguage(l); setV(all => ({ ...all, defaultLanguage: l })); }}><Icon icon={faGlobe} /><span className="sr-only">{t('Change language')}</span>{document.documentElement.lang.toUpperCase()}</button></div>
    <div role="progressbar" aria-valuemin={1} aria-valuemax={6} aria-valuenow={step + 1} aria-label={t('Setup progress')} className="grid grid-cols-6 gap-1">{titles.map((title, i) => <span key={title} className="h-1" style={{ background: i <= step ? 'var(--rm-primary)' : 'var(--rm-line)' }} />)}</div>
    <form className="rm-card p-5 space-y-5" onSubmit={next}>
      <h1 ref={heading} tabIndex={-1} className="text-lg font-semibold outline-none">{titles[step]}</h1>
      {step === 0 && <><p className="text-sm">{t('Setup connects ReelManager to Microsoft SQL Server, creates the tables and your administrator account. It locks itself afterwards.')}</p>
        {field({ name: 'setupToken', label: t('Setup token'), required: true, mono: true, hint: t('Stored on the server in {{path}}. A new one is created after 24 hours.', { path: status.data.setupTokenHintPath ?? '' }) })}
        <div className="rm-note"><p>{t('ReelManager is free software under the GNU AGPL-3.0, without any warranty. If you change it and offer it over a network, you must offer your source code to its users.')}</p><a className="rm-link" href="https://www.gnu.org/licenses/agpl-3.0.html" target="_blank" rel="noreferrer">{t('Read the license')}</a></div>
        {field({ name: 'license', label: t('I accept the license terms.'), type: 'checkbox', wide: true })}</>}
      {step === 1 && (requirements.error ? <p role="alert" className="rm-alert">{describe(requirements.error)}</p> : !requirements.data ? <LoadingState /> : <ul className="space-y-2">{requirements.data.checks.map(c => <li key={c.name} className="flex items-center justify-between gap-3 text-sm border rounded p-3" style={{ borderColor: 'var(--rm-line)' }}><span><strong>{t(c.name)}</strong><span className="block text-xs">{c.currentValue} · {t('Needed: {{value}}', { value: c.requiredValue })}</span></span>{c.passed ? <Icon icon={faCircleCheck} label={t('OK')} className="shrink-0" color="var(--rm-focus)" /> : <Icon icon={faCircleXmark} label={t('Failed')} className="shrink-0" color="var(--rm-danger)" />}</li>)}</ul>)}
      {step === 2 && <><div className="grid sm:grid-cols-2 gap-3">
        {field({ name: 'host', label: t('Server'), required: true, hint: t('For LocalDB enter (localdb)\\MSSQLLocalDB') })}{field({ name: 'instanceName', label: t('Named instance'), placeholder: 'SQLEXPRESS' })}{field({ name: 'port', label: t('Port'), type: 'number', min: 1, max: 65535, hint: t('Blank uses 1433 or the instance.') })}{field({ name: 'database', label: t('Database'), required: true, maxLength: 128 })}
        {field({ name: 'integratedSecurity', label: t('Use the Windows account of the server process'), type: 'checkbox', wide: true })}{!v.integratedSecurity && <>{field({ name: 'dbUser', label: t('SQL user'), required: !String(v.host).toLowerCase().startsWith('(localdb)') })}{field({ name: 'dbPassword', label: t('SQL password'), type: 'password' })}</>}
        {field({ name: 'createDatabaseIfNotExists', label: t('Create the database if it does not exist'), type: 'checkbox', wide: true })}{field({ name: 'encrypt', label: t('Encrypt the connection'), type: 'checkbox' })}{field({ name: 'trustServerCertificate', label: t('Accept a self-signed certificate'), type: 'checkbox', hint: t('Only for a server you control. The identity of the server is not verified.') })}</div>
        <button type="button" className="rm-btn rm-btn-secondary" disabled={busy} onClick={() => void test()}>{busy ? t('Working…') : t('Test connection')}</button>
        {connection?.success && <p role="status" className="rm-note">{t('Connected')}: {connection.serverEdition} · {connection.databaseName}{connection.isReelManagerInstalled && ' · ' + t('Contains ReelManager data. Sign in with its existing administrator in the next step.')}</p>}</>}
      {step === 3 && <div className="grid sm:grid-cols-2 gap-3">{([{ name: 'applicationName', label: t('Application name'), required: true }, { name: 'publicUrl', label: t('Public address'), type: 'url', required: true }, { name: 'defaultLanguage', label: t('Default language'), type: 'select', required: true, options: [{ value: 'en', label: 'English' }, { value: 'tr', label: 'Türkçe' }] }, { name: 'defaultCurrency', label: t('Default currency'), required: true, minLength: 3, maxLength: 3 },
        { name: 'adminFirstName', label: t('First name'), required: true }, { name: 'adminLastName', label: t('Last name'), required: true }, { name: 'adminEmail', label: t('Email'), type: 'email', required: true }, { name: 'adminUsername', label: t('Username'), required: true }, { name: 'adminPassword', label: t('Password'), type: 'password', required: true, minLength: 10, autoComplete: 'new-password', hint: t('Use at least 10 characters with upper and lower case letters and a digit.') }, { name: 'repeat', label: t('Repeat new password'), type: 'password', required: true, autoComplete: 'new-password' }] as Field[]).map(field)}</div>}
      {step === 4 && <><dl className="space-y-2 text-sm">{facts.map(([label, value]) => <div key={label} className="flex justify-between gap-4"><dt>{label}</dt><dd className="font-semibold text-right break-all">{value}</dd></div>)}</dl><p className="text-sm">{t('Setup now creates the tables. If it is interrupted, start it again with the same values.')}</p></>}
      {step === 5 && summary && <><p>{t('Version {{version}} is installed in {{database}}. Setup is locked.', { version: summary.version, database: summary.databaseName })}</p><button type="button" className="rm-btn rm-btn-primary" onClick={() => { void checkBootstrap().then(() => navigate('/login', { replace: true })); }}>{t('Go to sign-in')}</button></>}
      {error && <p role="alert" className="rm-alert">{error}</p>}
      {step < 5 && <div className="flex justify-between gap-2 pt-2"><button type="button" className="rm-btn rm-btn-secondary" disabled={step === 0 || busy} onClick={() => setStep(s => s - 1)}>{t('Back')}</button><button type="submit" className="rm-btn rm-btn-primary" disabled={!ready || busy}>{step === 4 ? (busy ? t('Installing…') : t('Install')) : t('Next')}</button></div>}
    </form></div></main>;
}

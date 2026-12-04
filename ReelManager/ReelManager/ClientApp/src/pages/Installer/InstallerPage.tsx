import React, { useEffect, useState } from 'react';
import { useNavigate } from 'react-router-dom';
import { CheckCircle2, XCircle, ShieldCheck, Database, Server, UserCog, ArrowRight, ArrowLeft } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';

interface ReqCheck {
  name: string;
  status: string;
  currentValue: string;
  requiredValue: string;
  passed: boolean;
}

interface DbTestResponse {
  success: boolean;
  serverVersion?: string;
  serverEdition?: string;
  compatibilityLevel?: number;
  databaseName?: string;
  errorMessage?: string;
}

interface InstallSummary {
  version: string;
  databaseName: string;
  serverVersion?: string;
  serverEdition?: string;
  scriptsApplied: number;
  adminEmail: string;
}

export default function InstallerPage() {
  const navigate = useNavigate();
  const { checkBootstrap, pushToast } = useAppStore();
  const [step, setStep] = useState(1);
  const [setupTokenHint, setSetupTokenHint] = useState<string>('');
  const [setupToken, setSetupToken] = useState('');
  const [acceptedLicense, setAcceptedLicense] = useState(false);
  const [reqs, setReqs] = useState<{ allPassed: boolean; runtimeVersion: string; operatingSystem: string; checks: ReqCheck[] } | null>(null);

  const [host, setHost] = useState('localhost');
  const [port, setPort] = useState(1433);
  const [instanceName, setInstanceName] = useState('');
  const [database, setDatabase] = useState('ReelManager');
  const [integratedSecurity, setIntegratedSecurity] = useState(false);
  const [encrypt, setEncrypt] = useState(true);
  const [trustServerCertificate, setTrustServerCertificate] = useState(false);
  const [createDatabaseIfNotExists, setCreateDatabaseIfNotExists] = useState(false);
  const [dbUser, setDbUser] = useState('');
  const [dbPassword, setDbPassword] = useState('');
  const [dbTestResult, setDbTestResult] = useState<DbTestResponse | null>(null);

  const [appName, setAppName] = useState('ReelManager');
  const [publicUrl, setPublicUrl] = useState(window.location.origin);
  const [language, setLanguage] = useState('en');
  const [currency, setCurrency] = useState('USD');

  const [firstName, setFirstName] = useState('');
  const [lastName, setLastName] = useState('');
  const [email, setEmail] = useState('');
  const [username, setUsername] = useState('admin');
  const [password, setPassword] = useState('');
  const [confirmPassword, setConfirmPassword] = useState('');

  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [installSummary, setInstallSummary] = useState<InstallSummary | null>(null);

  useEffect(() => {
    api.get<{ isInstalled: boolean; setupTokenHintPath?: string }>('/api/installer/status').then((s) => {
      if (s.isInstalled) {
        navigate('/login', { replace: true });
      } else {
        setSetupTokenHint(s.setupTokenHintPath || 'keys/setup.token');
      }
    }).catch(() => {});
  }, [navigate]);

  const loadRequirements = async () => {
    setError(null);
    try {
      const data = await api.get<typeof reqs>('/api/installer/requirements');
      setReqs(data);
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Failed to check requirements');
    }
  };

  const testDb = async () => {
    setBusy(true);
    setError(null);
    try {
      const res = await api.post<DbTestResponse>('/api/installer/database/test', {
        host,
        port,
        instanceName: instanceName || undefined,
        database,
        integratedSecurity,
        encrypt,
        trustServerCertificate,
        createDatabaseIfNotExists,
        username: dbUser,
        password: dbPassword,
        setupToken
      });
      setDbTestResult(res);
      if (res.success) pushToast('success', `Connected to Microsoft SQL Server (${res.serverEdition || res.serverVersion})`);
      else setError(res.errorMessage || 'Microsoft SQL Server connection failed');
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Connection test failed');
    } finally {
      setBusy(false);
    }
  };

  const runInstall = async () => {
    if (password.length < 10) {
      setError('Administrator password must be at least 10 characters.');
      return;
    }
    if (password !== confirmPassword) {
      setError('Passwords do not match.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const res = await api.post<InstallSummary>('/api/installer/install', {
        setupToken,
        acceptedLicense,
        database: {
          host,
          port,
          instanceName: instanceName || undefined,
          database,
          integratedSecurity,
          encrypt,
          trustServerCertificate,
          createDatabaseIfNotExists,
          username: dbUser,
          password: dbPassword
        },
        applicationName: appName,
        publicUrl,
        defaultLanguage: language,
        defaultTimeZone: 'UTC',
        defaultCurrency: currency,
        adminFirstName: firstName,
        adminLastName: lastName,
        adminEmail: email,
        adminUsername: username,
        adminPassword: password
      });
      setInstallSummary(res);
      setStep(9);
      await checkBootstrap();
    } catch (e) {
      setError(e instanceof ApiError ? e.message : 'Installation failed');
    } finally {
      setBusy(false);
    }
  };

  const steps = ['Welcome', 'License', 'Requirements', 'SQL Server', 'Validation', 'Application', 'Administrator', 'Install', 'Complete'];

  return (
    <div className="min-h-screen py-10 px-4 flex flex-col items-center justify-center" style={{ background: 'var(--rm-bg)' }}>
      <div className="w-full max-w-3xl">
        <div className="flex items-center justify-between mb-6">
          <div className="flex items-center gap-3">
            <div className="w-10 h-10 rounded-xl flex items-center justify-center text-white font-heading font-extrabold" style={{ background: 'var(--rm-primary)' }}>
              RM
            </div>
            <div>
              <h1 className="text-xl font-bold font-heading">ReelManager Setup Wizard</h1>
              <p className="text-xs" style={{ color: 'var(--rm-muted)' }}>Version 4.5.0 — Microsoft SQL Server Installation (Step {step} of 9)</p>
            </div>
          </div>
          <span className="text-xs font-semibold px-3 py-1 rounded-full" style={{ background: 'var(--rm-primary-soft)', color: 'var(--rm-primary)' }}>
            {steps[step - 1]}
          </span>
        </div>

        <div className="grid grid-cols-9 gap-1 mb-6">
          {steps.map((_, idx) => (
            <div
              key={idx}
              className="h-1.5 rounded-full"
              style={{ background: idx + 1 <= step ? 'var(--rm-primary)' : 'var(--rm-line)' }}
            />
          ))}
        </div>

        <div className="rm-card p-6 sm:p-8">
          {error && (
            <div className="mb-4 p-3 rounded-lg text-sm flex items-center gap-2" style={{ background: 'var(--rm-badge-danger-bg)', color: 'var(--rm-badge-danger-fg)' }}>
              <XCircle className="w-4 h-4 shrink-0" />
              <span>{error}</span>
            </div>
          )}

          {step === 1 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading">Welcome to ReelManager 4.5.0</h2>
              <p className="text-sm leading-relaxed" style={{ color: 'var(--rm-muted)' }}>
                This wizard guides you through configuring your Microsoft SQL Server connection, verifying system prerequisites,
                applying versioned T-SQL schema scripts, and creating your initial Super Administrator account.
              </p>
              <div>
                <label className="block text-xs font-semibold mb-1">One-Time Setup Token (found in <code>{setupTokenHint}</code>)</label>
                <input className="rm-input font-mono text-sm" value={setupToken} onChange={(e) => setSetupToken(e.target.value)} placeholder="Paste setup token from keys/setup.token" />
              </div>
              <div className="flex justify-end pt-4">
                <button type="button" className="rm-btn rm-btn-primary" disabled={!setupToken.trim()} onClick={() => setStep(2)}>
                  Continue <ArrowRight className="w-4 h-4" />
                </button>
              </div>
            </div>
          )}

          {step === 2 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading flex items-center gap-2"><ShieldCheck className="w-5 h-5" /> GNU AGPL-3.0 License Agreement</h2>
              <div className="p-4 rounded-lg border text-xs leading-relaxed max-h-48 overflow-y-auto" style={{ background: 'var(--rm-bg)', borderColor: 'var(--rm-line)' }}>
                ReelManager is free software licensed under the GNU Affero General Public License v3.0 (AGPL-3.0).
                If you modify this software and run it over a network, you must make the Corresponding Source available to users under AGPL-3.0.
                This program is distributed WITHOUT ANY WARRANTY.
              </div>
              <label className="flex items-center gap-2 text-sm cursor-pointer">
                <input type="checkbox" checked={acceptedLicense} onChange={(e) => setAcceptedLicense(e.target.checked)} />
                <span>I accept the terms of the GNU AGPL-3.0 License.</span>
              </label>
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(1)}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" disabled={!acceptedLicense} onClick={() => { setStep(3); loadRequirements(); }}>
                  Check Requirements <ArrowRight className="w-4 h-4" />
                </button>
              </div>
            </div>
          )}

          {step === 3 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading flex items-center gap-2"><Server className="w-5 h-5" /> System Requirements</h2>
              {reqs ? (
                <div className="space-y-2">
                  {reqs.checks.map((c) => (
                    <div key={c.name} className="flex items-center justify-between p-3 rounded-lg border text-sm" style={{ borderColor: 'var(--rm-line)' }}>
                      <div>
                        <div className="font-semibold">{c.name}</div>
                        <div className="text-xs" style={{ color: 'var(--rm-muted)' }}>{c.currentValue} (Required: {c.requiredValue})</div>
                      </div>
                      {c.passed ? <CheckCircle2 className="w-5 h-5" style={{ color: 'var(--rm-primary)' }} /> : <XCircle className="w-5 h-5" style={{ color: 'var(--rm-danger)' }} />}
                    </div>
                  ))}
                </div>
              ) : <p className="text-sm">Checking system environment...</p>}
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(2)}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" disabled={!reqs?.allPassed} onClick={() => setStep(4)}>
                  Configure SQL Server <ArrowRight className="w-4 h-4" />
                </button>
              </div>
            </div>
          )}

          {step === 4 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading flex items-center gap-2"><Database className="w-5 h-5" /> Microsoft SQL Server Configuration</h2>
              <p className="text-xs" style={{ color: 'var(--rm-muted)' }}>
                Supports SQL Server 2022 / 2025 (Express, Standard, Enterprise) and Windows LocalDB (e.g. <code>(localdb)\MSSQLLocalDB</code>).
              </p>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold mb-1">SQL Server Hostname</label>
                  <input className="rm-input" value={host} onChange={(e) => setHost(e.target.value)} placeholder="localhost or (localdb)\MSSQLLocalDB" />
                </div>
                <div>
                  <label className="block text-xs font-semibold mb-1">TCP Port (Default: 1433)</label>
                  <input className="rm-input" type="number" value={port} onChange={(e) => setPort(Number(e.target.value))} />
                </div>
                <div>
                  <label className="block text-xs font-semibold mb-1">Named Instance (optional, e.g. SQLEXPRESS)</label>
                  <input className="rm-input" value={instanceName} onChange={(e) => setInstanceName(e.target.value)} placeholder="Leave blank for default instance" />
                </div>
                <div>
                  <label className="block text-xs font-semibold mb-1">Database Name</label>
                  <input className="rm-input" value={database} onChange={(e) => setDatabase(e.target.value)} />
                </div>
                <div className="sm:col-span-2 flex flex-wrap gap-4 text-xs pt-1">
                  <label className="flex items-center gap-1.5 cursor-pointer">
                    <input type="checkbox" checked={integratedSecurity} onChange={(e) => setIntegratedSecurity(e.target.checked)} />
                    <span>Windows Integrated Authentication</span>
                  </label>
                  <label className="flex items-center gap-1.5 cursor-pointer">
                    <input type="checkbox" checked={encrypt} onChange={(e) => setEncrypt(e.target.checked)} />
                    <span>Encrypt Connection (TLS)</span>
                  </label>
                  <label className="flex items-center gap-1.5 cursor-pointer">
                    <input type="checkbox" checked={trustServerCertificate} onChange={(e) => setTrustServerCertificate(e.target.checked)} />
                    <span>Trust Server Certificate</span>
                  </label>
                  <label className="flex items-center gap-1.5 cursor-pointer">
                    <input type="checkbox" checked={createDatabaseIfNotExists} onChange={(e) => setCreateDatabaseIfNotExists(e.target.checked)} />
                    <span>Create database if it does not exist</span>
                  </label>
                </div>
                {!integratedSecurity && (
                  <>
                    <div><label className="block text-xs font-semibold mb-1">SQL Server Username</label><input className="rm-input" value={dbUser} onChange={(e) => setDbUser(e.target.value)} /></div>
                    <div><label className="block text-xs font-semibold mb-1">SQL Server Password</label><input className="rm-input" type="password" value={dbPassword} onChange={(e) => setDbPassword(e.target.value)} /></div>
                  </>
                )}
              </div>
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(3)}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" onClick={() => setStep(5)}>Validate Connection <ArrowRight className="w-4 h-4" /></button>
              </div>
            </div>
          )}

          {step === 5 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading">SQL Server Validation</h2>
              <p className="text-sm" style={{ color: 'var(--rm-muted)' }}>Test connectivity, SQL Server version, edition, and compatibility level before applying T-SQL scripts.</p>
              <button type="button" className="rm-btn rm-btn-primary" disabled={busy} onClick={testDb}>
                {busy ? 'Testing...' : 'Test SQL Server Connection'}
              </button>
              {dbTestResult?.success && (
                <div className="p-3 rounded-lg text-sm space-y-1" style={{ background: 'var(--rm-badge-success-bg)', color: 'var(--rm-badge-success-fg)' }}>
                  <div><strong>Connected to Microsoft SQL Server!</strong></div>
                  <div className="text-xs">Version: {dbTestResult.serverVersion}</div>
                  <div className="text-xs">Edition: {dbTestResult.serverEdition} · Compatibility Level: {dbTestResult.compatibilityLevel} · Database: {dbTestResult.databaseName}</div>
                </div>
              )}
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(4)}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" disabled={!dbTestResult?.success && !createDatabaseIfNotExists} onClick={() => setStep(6)}>Continue <ArrowRight className="w-4 h-4" /></button>
              </div>
            </div>
          )}

          {step === 6 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading">Application Configuration</h2>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div><label className="block text-xs font-semibold mb-1">Application Name</label><input className="rm-input" value={appName} onChange={(e) => setAppName(e.target.value)} /></div>
                <div><label className="block text-xs font-semibold mb-1">Public URL</label><input className="rm-input" value={publicUrl} onChange={(e) => setPublicUrl(e.target.value)} /></div>
                <div>
                  <label className="block text-xs font-semibold mb-1">Default Language</label>
                  <select className="rm-input" value={language} onChange={(e) => setLanguage(e.target.value)}>
                    <option value="en">English</option>
                    <option value="tr">Türkçe</option>
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-semibold mb-1">Default Currency</label>
                  <select className="rm-input" value={currency} onChange={(e) => setCurrency(e.target.value)}>
                    <option value="USD">USD ($)</option>
                    <option value="EUR">EUR (€)</option>
                    <option value="TRY">TRY (₺)</option>
                  </select>
                </div>
              </div>
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(5)}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" onClick={() => setStep(7)}>Administrator Account <ArrowRight className="w-4 h-4" /></button>
              </div>
            </div>
          )}

          {step === 7 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading flex items-center gap-2"><UserCog className="w-5 h-5" /> Super Administrator Account</h2>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
                <div><label className="block text-xs font-semibold mb-1">First Name</label><input className="rm-input" value={firstName} onChange={(e) => setFirstName(e.target.value)} required /></div>
                <div><label className="block text-xs font-semibold mb-1">Last Name</label><input className="rm-input" value={lastName} onChange={(e) => setLastName(e.target.value)} required /></div>
                <div><label className="block text-xs font-semibold mb-1">Email</label><input className="rm-input" type="email" value={email} onChange={(e) => setEmail(e.target.value)} required /></div>
                <div><label className="block text-xs font-semibold mb-1">Username</label><input className="rm-input" value={username} onChange={(e) => setUsername(e.target.value)} required /></div>
                <div><label className="block text-xs font-semibold mb-1">Password (min 10 chars)</label><input className="rm-input" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required /></div>
                <div><label className="block text-xs font-semibold mb-1">Confirm Password</label><input className="rm-input" type="password" value={confirmPassword} onChange={(e) => setConfirmPassword(e.target.value)} required /></div>
              </div>
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(6)}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" disabled={!email || !firstName || password.length < 10} onClick={() => setStep(8)}>Review &amp; Install <ArrowRight className="w-4 h-4" /></button>
              </div>
            </div>
          )}

          {step === 8 && (
            <div className="space-y-4">
              <h2 className="text-lg font-bold font-heading">Ready to Install ReelManager 4.5.0</h2>
              <div className="p-4 rounded-lg border text-sm space-y-1.5" style={{ background: 'var(--rm-bg)', borderColor: 'var(--rm-line)' }}>
                <div><strong>Database Engine:</strong> Microsoft SQL Server ({host}{instanceName ? `\\${instanceName}` : ''} / {database})</div>
                <div><strong>Application:</strong> {appName} ({publicUrl})</div>
                <div><strong>Administrator:</strong> {firstName} {lastName} &lt;{email}&gt;</div>
                <div><strong>Actions:</strong> Execute 7 versioned T-SQL scripts, seed RBAC permissions &amp; categories, create SuperAdmin, save ConnectionStrings.ReelManager to appsettings.json, and permanently lock installer.</div>
              </div>
              <div className="flex justify-between pt-4">
                <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setStep(7)} disabled={busy}><ArrowLeft className="w-4 h-4" /> Back</button>
                <button type="button" className="rm-btn rm-btn-primary" disabled={busy} onClick={runInstall}>
                  {busy ? 'Installing...' : 'Execute Installation'}
                </button>
              </div>
            </div>
          )}

          {step === 9 && installSummary && (
            <div className="space-y-4 text-center py-4">
              <CheckCircle2 className="w-12 h-12 mx-auto" style={{ color: 'var(--rm-primary)' }} />
              <h2 className="text-xl font-bold font-heading">Installation Complete</h2>
              <p className="text-sm" style={{ color: 'var(--rm-muted)' }}>
                ReelManager <strong>{installSummary.version}</strong> is installed on Microsoft SQL Server database <strong>{installSummary.databaseName}</strong> ({installSummary.scriptsApplied} T-SQL scripts applied).
                The installer is now permanently locked.
              </p>
              <button type="button" className="rm-btn rm-btn-primary mt-2" onClick={() => navigate('/login', { replace: true })}>
                Proceed to Sign In <ArrowRight className="w-4 h-4" />
              </button>
            </div>
          )}
        </div>
      </div>
    </div>
  );
}

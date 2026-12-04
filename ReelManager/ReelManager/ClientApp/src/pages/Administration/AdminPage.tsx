import React, { useEffect, useState } from 'react';
import { Plus, HardDriveDownload, RefreshCw, ShieldCheck, KeyRound } from 'lucide-react';
import { api, ApiError } from '@/services/api';
import { useAppStore } from '@/stores/authStore';
import { Badge, Card, EmptyState, LoadingState, Modal, PageHeader } from '@/components/common/UI';

export default function AdminPage({
  section
}: {
  section: 'users' | 'api-keys' | 'audit' | 'backup' | 'updates' | 'settings' | 'health' | 'account' | 'notifications' | 'activity';
}) {
  const { user, pushToast } = useAppStore();
  const [data, setData] = useState<any>(null);
  const [loading, setLoading] = useState(true);
  const [open, setOpen] = useState(false);

  const [newKeyName, setNewKeyName] = useState('');
  const [createdKey, setCreatedKey] = useState<string | null>(null);
  const [mfaSetup, setMfaSetup] = useState<{ secretKey: string; otpAuthUri: string; recoveryCodes: string[] } | null>(null);
  const [mfaCode, setMfaCode] = useState('');

  const load = async () => {
    setLoading(true);
    try {
      const url =
        section === 'users' ? '/api/users'
        : section === 'api-keys' ? '/api/api-keys'
        : section === 'audit' ? '/api/audit?limit=100'
        : section === 'backup' ? '/api/backup'
        : section === 'updates' ? '/api/updates/check'
        : section === 'settings' ? '/api/settings'
        : section === 'health' ? '/api/system'
        : section === 'account' ? '/api/account/sessions'
        : section === 'notifications' ? '/api/notifications'
        : '/api/dashboard/activity?limit=50';
      setData(await api.get<any>(url));
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Failed to load data');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => { load(); }, [section]);

  const createBackup = async () => {
    try {
      await api.post('/api/backup');
      pushToast('success', 'Verified backup archive created.');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Backup failed');
    }
  };

  const createApiKey = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const res = await api.post<{ apiKey: string }>('/api/api-keys', { name: newKeyName });
      setCreatedKey(res.apiKey);
      setNewKeyName('');
      load();
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Failed to create API key');
    }
  };

  const startMfa = async () => {
    const res = await api.post<{ secretKey: string; otpAuthUri: string; recoveryCodes: string[] }>('/api/auth/mfa/setup');
    setMfaSetup(res);
  };

  const confirmMfa = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await api.post('/api/auth/mfa/verify', { code: mfaCode });
      pushToast('success', 'Two-factor authentication enabled!');
      setMfaSetup(null); setMfaCode('');
    } catch (err) {
      pushToast('error', err instanceof ApiError ? err.message : 'Invalid TOTP code');
    }
  };

  return (
    <div className="space-y-6">
      <PageHeader
        title={section.toUpperCase().replace('-', ' ')}
        actions={
          <>
            <button type="button" className="rm-btn rm-btn-secondary" onClick={load}><RefreshCw className="w-4 h-4" /> Refresh</button>
            {section === 'backup' && <button type="button" className="rm-btn rm-btn-primary" onClick={createBackup}><HardDriveDownload className="w-4 h-4" /> Create Backup</button>}
            {section === 'api-keys' && <button type="button" className="rm-btn rm-btn-primary" onClick={() => setOpen(true)}><Plus className="w-4 h-4" /> New API Key</button>}
          </>
        }
      />

      {section === 'account' && (
        <Card title="Two-Factor Authentication (TOTP MFA)" subtitle={`Signed in as ${user?.email} (${user?.roles.join(', ')})`}>
          <div className="space-y-3">
            <div className="flex items-center gap-3">
              <Badge tone={user?.mfaEnabled ? 'success' : 'warning'}>{user?.mfaEnabled ? 'MFA Enabled' : 'MFA Disabled'}</Badge>
              {!user?.mfaEnabled && <button type="button" className="rm-btn rm-btn-primary" onClick={startMfa}><ShieldCheck className="w-4 h-4" /> Enable TOTP MFA</button>}
            </div>
            {mfaSetup && (
              <div className="p-4 rounded-lg border space-y-3" style={{ background: 'var(--rm-bg)', borderColor: 'var(--rm-line)' }}>
                <div className="text-xs"><strong>Secret Key:</strong> <code className="font-mono">{mfaSetup.secretKey}</code></div>
                <div className="text-xs"><strong>Recovery Codes (save securely):</strong> {mfaSetup.recoveryCodes.join(', ')}</div>
                <form onSubmit={confirmMfa} className="flex gap-2 max-w-sm">
                  <input className="rm-input font-mono" value={mfaCode} onChange={(e) => setMfaCode(e.target.value)} placeholder="6-digit code" required />
                  <button type="submit" className="rm-btn rm-btn-primary">Verify</button>
                </form>
              </div>
            )}
          </div>
        </Card>
      )}

      {createdKey && (
        <Card title="New API Key Generated (Shown Once)">
          <code className="block p-3 rounded font-mono text-xs break-all" style={{ background: 'var(--rm-bg)' }}>{createdKey}</code>
        </Card>
      )}

      <Card>
        {loading ? <LoadingState /> : !data ? <EmptyState title="No data available" /> : Array.isArray(data) ? (
          data.length === 0 ? <EmptyState title="No records found" /> : (
            <div className="overflow-x-auto">
              <table className="rm-table">
                <thead>
                  <tr>
                    {Object.keys(data[0]).slice(0, 6).map((k) => <th key={k}>{k}</th>)}
                  </tr>
                </thead>
                <tbody>
                  {data.map((row: any, idx: number) => (
                    <tr key={row.id ?? row.sessionId ?? idx}>
                      {Object.keys(data[0]).slice(0, 6).map((k) => (
                        <td key={k} className="text-xs">{typeof row[k] === 'object' ? JSON.stringify(row[k]) : String(row[k] ?? '-')}</td>
                      ))}
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          )
        ) : (
          <pre className="p-4 rounded-lg text-xs overflow-x-auto font-mono" style={{ background: 'var(--rm-bg)', border: '1px solid var(--rm-line)' }}>
            {JSON.stringify(data, null, 2)}
          </pre>
        )}
      </Card>

      <Modal open={open} title="Create Scoped API Key" onClose={() => setOpen(false)}>
        <form onSubmit={createApiKey} className="space-y-3">
          <div><label className="block text-xs font-semibold mb-1">Key Name *</label><input className="rm-input" value={newKeyName} onChange={(e) => setNewKeyName(e.target.value)} placeholder="e.g. CI Pipeline / Pick-and-Place Sync" required /></div>
          <div className="flex justify-end gap-2">
            <button type="button" className="rm-btn rm-btn-secondary" onClick={() => setOpen(false)}>Cancel</button>
            <button type="submit" className="rm-btn rm-btn-primary"><KeyRound className="w-4 h-4" /> Generate</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}

import React, { useEffect, useState } from 'react';
import ReactDOM from 'react-dom/client';
import { HardDrive, Globe, ShieldCheck, CheckCircle2, AlertCircle, Database } from 'lucide-react';

interface SqlDetection {
  platform: string;
  detected: boolean;
  instances: string[];
  localDbAvailable: boolean;
  recommendation: string;
}

declare global {
  interface Window {
    reelManagerDesktop?: {
      detectLocalSqlServer: () => Promise<SqlDetection>;
      startLocalBackend: () => Promise<{ ok: boolean; url?: string; error?: string }>;
      stopLocalBackend: () => Promise<{ ok: boolean }>;
      testRemoteServer: (url: string) => Promise<{ ok: boolean; version?: string; url?: string; error?: string }>;
      saveCredential: (key: string, value: string) => Promise<boolean>;
      loadCredential: (key: string) => Promise<string | null>;
      notify: (title: string, body: string) => Promise<boolean>;
    };
  }
}

function DesktopApp() {
  const [mode, setMode] = useState<'choose' | 'local' | 'remote'>('choose');
  const [remoteUrl, setRemoteUrl] = useState('https://reelmanager.com.tr');
  const [connectedUrl, setConnectedUrl] = useState<string | null>(null);
  const [statusMsg, setStatusMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const [sqlInfo, setSqlInfo] = useState<SqlDetection | null>(null);

  useEffect(() => {
    window.reelManagerDesktop?.detectLocalSqlServer().then(setSqlInfo).catch(() => {});
  }, []);

  const launchLocal = async () => {
    setBusy(true); setError(null);
    try {
      const res = await window.reelManagerDesktop?.startLocalBackend();
      if (res?.ok && res.url) {
        setConnectedUrl(res.url);
        setStatusMsg(`Local Mode active on loopback ${res.url} (Microsoft SQL Server backend)`);
        setMode('local');
        await window.reelManagerDesktop?.notify('ReelManager Local Mode', `Backend ready at ${res.url}`);
      } else {
        setError(res?.error || 'Failed to start local backend.');
      }
    } finally { setBusy(false); }
  };

  const connectRemote = async (e: React.FormEvent) => {
    e.preventDefault();
    setBusy(true); setError(null);
    try {
      const res = await window.reelManagerDesktop?.testRemoteServer(remoteUrl);
      if (res?.ok && res.url) {
        setConnectedUrl(res.url);
        setStatusMsg(`Connected to Remote Server ${res.url} (v${res.version})`);
        await window.reelManagerDesktop?.saveCredential('last_remote_url', res.url);
      } else {
        setError(res?.error || 'Server unreachable.');
      }
    } finally { setBusy(false); }
  };

  return (
    <div style={{ minHeight: '100vh', display: 'flex', alignItems: 'center', justifyContent: 'center', padding: 24, background: '#faf7f1' }}>
      <div style={{ width: '100%', maxWidth: 720, background: '#fffdfa', border: '1px solid #e6d8ca', borderRadius: 16, padding: 32, boxShadow: '0 12px 28px rgba(38,19,17,0.08)' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 12, marginBottom: 20 }}>
          <div style={{ width: 42, height: 42, borderRadius: 10, background: '#1c3934', color: '#fff', display: 'flex', alignItems: 'center', justifyContent: 'center', fontWeight: 800 }}>RM</div>
          <div>
            <h1 style={{ margin: 0, fontSize: 20 }}>ReelManager Desktop</h1>
            <div style={{ fontSize: 12, color: '#665b59' }}>v4.5.0 • Electron + React • Microsoft SQL Server Architecture • Sandboxed</div>
          </div>
        </div>

        {sqlInfo && (
          <div style={{ background: sqlInfo.detected ? '#e2ede8' : '#fef3c7', color: sqlInfo.detected ? '#1c3934' : '#78350f', padding: '10px 14px', borderRadius: 9, fontSize: 12, marginBottom: 16 }}>
            <div style={{ fontWeight: 700, display: 'flex', alignItems: 'center', gap: 6 }}>
              <Database size={14} /> Microsoft SQL Server Detection ({sqlInfo.platform})
            </div>
            <div style={{ marginTop: 4 }}>{sqlInfo.recommendation}</div>
            {sqlInfo.instances.length > 0 && (
              <div style={{ marginTop: 4, fontFamily: 'monospace' }}>Detected: {sqlInfo.instances.join(', ')}</div>
            )}
          </div>
        )}

        {error && (
          <div style={{ background: '#f9e5ea', color: '#8b1425', padding: '10px 14px', borderRadius: 9, fontSize: 13, marginBottom: 16, display: 'flex', alignItems: 'center', gap: 8 }}>
            <AlertCircle size={16} /> {error}
          </div>
        )}

        {statusMsg && (
          <div style={{ background: '#e2ede8', color: '#1c3934', padding: '10px 14px', borderRadius: 9, fontSize: 13, marginBottom: 16, display: 'flex', alignItems: 'center', gap: 8 }}>
            <CheckCircle2 size={16} /> {statusMsg}
          </div>
        )}

        {mode === 'choose' && (
          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
            <button
              type="button"
              disabled={busy}
              onClick={launchLocal}
              style={{ textAlign: 'left', padding: 20, borderRadius: 12, border: '1px solid #e6d8ca', background: '#faf7f1', cursor: 'pointer' }}
            >
              <HardDrive size={24} color="#1c3934" />
              <div style={{ fontWeight: 700, marginTop: 10 }}>Local Server Mode (MSSQL)</div>
              <div style={{ fontSize: 12, color: '#665b59', marginTop: 4 }}>Starts local loopback-only .NET 10 backend connected to your local Microsoft SQL Server Express or LocalDB instance.</div>
            </button>

            <button
              type="button"
              onClick={() => setMode('remote')}
              style={{ textAlign: 'left', padding: 20, borderRadius: 12, border: '1px solid #e6d8ca', background: '#faf7f1', cursor: 'pointer' }}
            >
              <Globe size={24} color="#1c3934" />
              <div style={{ fontWeight: 700, marginTop: 10 }}>Remote Server Mode</div>
              <div style={{ fontSize: 12, color: '#665b59', marginTop: 4 }}>Connect to your self-hosted ReelManager server over HTTPS /api.</div>
            </button>
          </div>
        )}

        {mode === 'remote' && (
          <form onSubmit={connectRemote} style={{ display: 'flex', flexDirection: 'column', gap: 12 }}>
            <label style={{ fontSize: 12, fontWeight: 600 }}>ReelManager Server URL</label>
            <input
              value={remoteUrl}
              onChange={(e) => setRemoteUrl(e.target.value)}
              style={{ padding: '10px 12px', borderRadius: 9, border: '1px solid #cdb5a3', fontSize: 14 }}
              placeholder="https://reelmanager.example.com"
              required
            />
            <div style={{ display: 'flex', gap: 10 }}>
              <button type="button" onClick={() => setMode('choose')} style={{ padding: '10px 16px', borderRadius: 9, border: '1px solid #e6d8ca', background: '#f2ebe2', cursor: 'pointer' }}>Back</button>
              <button type="submit" disabled={busy} style={{ padding: '10px 16px', borderRadius: 9, border: 'none', background: '#1c3934', color: '#fff', fontWeight: 600, cursor: 'pointer' }}>
                {busy ? 'Testing...' : 'Verify & Connect'}
              </button>
            </div>
          </form>
        )}

        {connectedUrl && (
          <div style={{ marginTop: 18, paddingTop: 14, borderTop: '1px solid #e6d8ca', display: 'flex', justifyContent: 'space-between', alignItems: 'center', fontSize: 12, color: '#665b59' }}>
            <span style={{ display: 'flex', alignItems: 'center', gap: 6 }}><ShieldCheck size={15} color="#1c3934" /> Active Endpoint: <strong>{connectedUrl}</strong></span>
            <a href={connectedUrl} target="_blank" rel="noreferrer" style={{ color: '#1c3934', fontWeight: 600 }}>Open Workspace</a>
          </div>
        )}
      </div>
    </div>
  );
}

ReactDOM.createRoot(document.getElementById('root')!).render(
  <React.StrictMode><DesktopApp /></React.StrictMode>
);

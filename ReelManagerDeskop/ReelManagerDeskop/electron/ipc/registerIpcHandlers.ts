import { ipcMain, dialog, Notification, IpcMainInvokeEvent } from 'electron';
import { detectLocalSqlServer, startLocalBackend, stopLocalBackend } from '../backend/localBackendManager';
import { loadSecureCredential, saveSecureCredential } from '../storage/secureProfileStore';

function assertTrustedSender(evt: IpcMainInvokeEvent): void {
  const url = evt.senderFrame?.url ?? '';
  if (!url.startsWith('file://') && !url.startsWith('http://localhost:') && !url.startsWith('http://127.0.0.1:')) {
    throw new Error('Untrusted IPC sender blocked.');
  }
}

export function registerIpcHandlers(): void {
  ipcMain.handle('mssql:detect', async (evt) => {
    assertTrustedSender(evt);
    return detectLocalSqlServer();
  });

  ipcMain.handle('backend:startLocal', async (evt) => {
    assertTrustedSender(evt);
    return startLocalBackend();
  });

  ipcMain.handle('backend:stopLocal', async (evt) => {
    assertTrustedSender(evt);
    stopLocalBackend();
    return { ok: true };
  });

  ipcMain.handle('server:test', async (evt, serverUrl: unknown) => {
    assertTrustedSender(evt);
    if (typeof serverUrl !== 'string' || !/^https?:\/\/.+/i.test(serverUrl.trim())) {
      return { ok: false, error: 'Server URL must start with https:// or http://' };
    }
    const clean = serverUrl.trim().replace(/\/+$/, '');
    try {
      const resp = await fetch(`${clean}/api/system/version`);
      if (!resp.ok) return { ok: false, error: `HTTP ${resp.status}` };
      const json = await resp.json();
      return { ok: true, version: json?.data?.version || '1.0.0', url: clean };
    } catch (e: unknown) {
      return { ok: false, error: e instanceof Error ? e.message : 'Connection failed' };
    }
  });

  ipcMain.handle('credentials:save', (evt, key: unknown, secretValue: unknown) => {
    assertTrustedSender(evt);
    if (typeof key !== 'string' || typeof secretValue !== 'string' || !key.trim()) {
      throw new Error('Invalid credential arguments');
    }
    return saveSecureCredential(key.trim(), secretValue);
  });

  ipcMain.handle('credentials:load', (evt, key: unknown) => {
    assertTrustedSender(evt);
    if (typeof key !== 'string' || !key.trim()) return null;
    return loadSecureCredential(key.trim());
  });

  ipcMain.handle('dialog:openFile', async (evt) => {
    assertTrustedSender(evt);
    const res = await dialog.showOpenDialog({ properties: ['openFile'] });
    return res.canceled ? null : res.filePaths[0];
  });

  ipcMain.handle('notify:show', (evt, title: unknown, body: unknown) => {
    assertTrustedSender(evt);
    if (Notification.isSupported()) {
      new Notification({
        title: String(title ?? 'ReelManager').slice(0, 80),
        body: String(body ?? '').slice(0, 200)
      }).show();
    }
    return true;
  });
}

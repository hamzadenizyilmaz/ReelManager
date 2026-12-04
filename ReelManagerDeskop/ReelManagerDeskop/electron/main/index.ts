import { app, BrowserWindow, shell } from 'electron';
import path from 'node:path';
import { stopLocalBackend } from '../backend/localBackendManager';
import { registerIpcHandlers } from '../ipc/registerIpcHandlers';

const ALLOWED_EXTERNAL_PROTOCOLS = new Set(['https:', 'http:']);

function createWindow(): void {
  const win = new BrowserWindow({
    width: 1360,
    height: 860,
    minWidth: 960,
    minHeight: 640,
    title: 'ReelManager Desktop',
    webPreferences: {
      preload: path.join(__dirname, '../preload/index.js'),
      nodeIntegration: false,
      contextIsolation: true,
      sandbox: true,
      webSecurity: true
    }
  });

  win.webContents.on('will-navigate', (event, navigationUrl) => {
    try {
      const parsed = new URL(navigationUrl);
      if (parsed.protocol !== 'file:' && parsed.hostname !== '127.0.0.1' && parsed.hostname !== 'localhost') {
        event.preventDefault();
      }
    } catch {
      event.preventDefault();
    }
  });

  win.webContents.setWindowOpenHandler(({ url }) => {
    try {
      const parsed = new URL(url);
      if (ALLOWED_EXTERNAL_PROTOCOLS.has(parsed.protocol)) {
        shell.openExternal(url);
      }
    } catch {
      // Ignore malformed URLs
    }
    return { action: 'deny' };
  });

  if (process.env.VITE_DEV_SERVER_URL) {
    win.loadURL(process.env.VITE_DEV_SERVER_URL);
  } else {
    win.loadFile(path.join(__dirname, '../../dist/index.html'));
  }

  // Support headless smoke verification via --smoke-test
  if (process.argv.includes('--smoke-test')) {
    win.webContents.once('did-finish-load', () => {
      setTimeout(() => {
        app.exit(0);
      }, 1500);
    });
  }
}

registerIpcHandlers();
app.whenReady().then(createWindow);
app.on('before-quit', stopLocalBackend);
app.on('window-all-closed', () => {
  stopLocalBackend();
  if (process.platform !== 'darwin') app.quit();
});

import { contextBridge, ipcRenderer } from 'electron';

contextBridge.exposeInMainWorld('reelManagerDesktop', {
  detectLocalSqlServer: () => ipcRenderer.invoke('mssql:detect'),
  startLocalBackend: () => ipcRenderer.invoke('backend:startLocal'),
  stopLocalBackend: () => ipcRenderer.invoke('backend:stopLocal'),
  testRemoteServer: (url: string) => ipcRenderer.invoke('server:test', url),
  saveCredential: (key: string, value: string) => ipcRenderer.invoke('credentials:save', key, value),
  loadCredential: (key: string) => ipcRenderer.invoke('credentials:load', key),
  openFileDialog: () => ipcRenderer.invoke('dialog:openFile'),
  notify: (title: string, body: string) => ipcRenderer.invoke('notify:show', title, body)
});

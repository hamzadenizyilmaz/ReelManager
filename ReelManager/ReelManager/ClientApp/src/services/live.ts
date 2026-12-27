import type { HubConnection } from '@microsoft/signalr';

/** Listens for server events and republishes them as window events. Data is always read through the API afterwards. */
export function connectLive(): () => void {
  let connection: HubConnection | undefined;
  let closed = false, late = false;
  let retry: ReturnType<typeof setTimeout> | undefined;
  const announce = () => window.dispatchEvent(new CustomEvent('rm:changed'));
  const start = async () => {
    if (closed || !connection) return;
    // Pages have just read their data on the first start. After a gap they read it again.
    try { await connection.start(); if (late) announce(); }
    catch { late = true; if (!closed) retry = setTimeout(start, 30_000); }
  };
  void import('@microsoft/signalr').then(({ HubConnectionBuilder, LogLevel }) => {
    if (closed) return;
    connection = new HubConnectionBuilder().withUrl('/hubs/notifications').configureLogging(LogLevel.None)
      .withAutomaticReconnect([0, 2000, 10_000, 30_000]).build();
    connection.on('changed', announce);
    connection.onreconnected(announce);
    connection.onclose(() => { late = true; if (!closed) retry = setTimeout(start, 30_000); });
    void start();
  });
  return () => { closed = true; clearTimeout(retry); void connection?.stop(); };
}

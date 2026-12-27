import { useCallback, useEffect, useRef, useState } from 'react';
import { api } from './api';

/**
 * Loads one resource. Late answers of an earlier address are dropped, errors stay visible until the next attempt.
 * With `live` the data is read again when the server announces a change. That happens quietly: rows stay readable and a failed refresh keeps them.
 */
export function useLoad<T>(path: string | null, live = false) {
  const [state, setState] = useState<{ data: T | null; error: unknown; loading: boolean }>({ data: null, error: null, loading: path !== null });
  const current = useRef<AbortController | null>(null);
  const read = useCallback(async (quiet: boolean) => {
    if (quiet && current.current) return; // A running request already brings the newest data.
    current.current?.abort();
    if (!path) { current.current = null; setState({ data: null, error: null, loading: false }); return; }
    const controller = current.current = new AbortController();
    if (!quiet) setState(s => ({ ...s, loading: true, error: null }));
    try {
      const data = await api.get<T>(path, controller.signal);
      if (!controller.signal.aborted) setState({ data, error: null, loading: false });
    } catch (error) {
      if (!controller.signal.aborted && !quiet) setState({ data: null, error, loading: false });
    } finally { if (current.current === controller) current.current = null; }
  }, [path]);
  const reload = useCallback(() => read(false), [read]);
  useEffect(() => { void reload(); return () => { current.current?.abort(); current.current = null; }; }, [reload]);
  useEffect(() => {
    if (!live) return;
    let missed = false;
    const refresh = () => { missed = document.hidden; if (!missed) void read(true); };
    const shown = () => { if (missed) refresh(); };
    window.addEventListener('rm:changed', refresh);
    document.addEventListener('visibilitychange', shown);
    return () => { window.removeEventListener('rm:changed', refresh); document.removeEventListener('visibilitychange', shown); };
  }, [live, read]);
  return { ...state, reload };
}

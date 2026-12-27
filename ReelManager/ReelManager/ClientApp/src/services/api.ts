import errors from '../locales/errors.json' with { type: 'json' };

export interface Paged<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number }

type Catalog = Record<string, { id: string; en: string; tr: string; causeEn: string; causeTr: string }>;
export const errorCatalog = errors as Catalog;
const language = () => (localStorage.getItem('rm_lang') === 'tr' ? 'tr' : 'en');

/** Every failure carries a catalog code, also when the server never answered. */
export class ApiError extends Error {
  status: number;
  code: string;
  errorCode?: string;
  errors?: string[];
  correlationId?: string;

  constructor(status: number, code: string, message?: string, details?: { errors?: string[]; correlationId?: string; errorCode?: string }) {
    super(message || errorCatalog[code]?.[language()] || code);
    this.status = status;
    this.code = code;
    this.errors = details?.errors;
    this.correlationId = details?.correlationId;
    this.errorCode = details?.errorCode ?? errorCatalog[code]?.id;
  }
}

/** A problem found in the browser before anything was sent. */
export class InputError extends Error {}

export function describe(error: unknown): string {
  if (error instanceof InputError) return error.message;
  if (error instanceof ApiError) return `${error.message}${error.errorCode ? ` (${error.errorCode})` : ''}`;
  return errorCatalog.INTERNAL_ERROR[language()];
}

const REQUEST_TIMEOUT_MS = 30_000;
interface Options { signal?: AbortSignal; restoreId?: number; timeout?: number }

async function request<T>(method: string, path: string, body?: unknown, options: Options = {}): Promise<T> {
  const { signal, restoreId } = options;
  const controller = new AbortController();
  let timedOut = false;
  const timer = setTimeout(() => { timedOut = true; controller.abort(); }, options.timeout ?? REQUEST_TIMEOUT_MS);
  const cancel = () => controller.abort();
  if (signal?.aborted) cancel();
  else signal?.addEventListener('abort', cancel, { once: true });

  const headers: Record<string, string> = {
    'X-ReelManager-Client': 'web',
    'Accept': 'application/json, application/problem+json',
    'Accept-Language': language()
  };
  if (restoreId) headers['X-Confirm-Restore'] = 'RESTORE-' + restoreId;
  if (body !== undefined && !(body instanceof FormData)) headers['Content-Type'] = 'application/json';

  try {
    let res: Response, payload: Record<string, any> | null;
    try {
      res = await fetch(path, {
        method, headers, credentials: 'include', cache: 'no-store', signal: controller.signal,
        body: body instanceof FormData ? body : body !== undefined ? JSON.stringify(body) : undefined
      });
      payload = (res.headers.get('content-type') || '').includes('json') ? await res.json().catch(() => null) : null;
    } catch (error) {
      if (signal?.aborted) throw error;
      throw new ApiError(0, timedOut ? 'REQUEST_TIMEOUT' : 'NETWORK_ERROR');
    }

    if (!res.ok) {
      if (res.status === 401) window.dispatchEvent(new CustomEvent('rm:unauthorized'));
      throw new ApiError(res.status, payload?.code || 'INVALID_RESPONSE', payload?.detail,
        { errors: payload?.errors, correlationId: payload?.correlationId, errorCode: payload?.errorCode });
    }
    if (res.status === 204) return null as T;
    if (payload?.success !== true) throw new ApiError(res.status, 'INVALID_RESPONSE');
    return (payload.data ?? null) as T;
  } finally {
    signal?.removeEventListener('abort', cancel);
    clearTimeout(timer);
  }
}

export const api = {
  restore: (id: number, currentPassword: string) => request<{ preRestoreSafetyBackup: string }>('POST', `/api/backup/${id}/restore`, { currentPassword }, { restoreId: id, timeout: 7_200_000 }),
  get: <T>(path: string, signal?: AbortSignal) => request<T>('GET', path, undefined, { signal }),
  post: <T>(path: string, body?: unknown, timeout?: number) => request<T>('POST', path, body, { timeout }),
  put: <T>(path: string, body?: unknown) => request<T>('PUT', path, body),
  delete: <T>(path: string) => request<T>('DELETE', path)
};

/** Builds a query string from defined values only. */
export function query(values: Record<string, unknown>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(values)) if (value !== undefined && value !== null && value !== '' && value !== false) params.set(key, String(value));
  const text = params.toString();
  return text ? '?' + text : '';
}

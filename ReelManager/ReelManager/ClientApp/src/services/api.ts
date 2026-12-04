export interface ApiEnvelope<T> {
  success: boolean;
  data: T;
  message?: string;
  correlationId?: string;
  timestamp: string;
}

export class ApiError extends Error {
  status: number;
  code: string;
  errors?: string[];
  correlationId?: string;

  constructor(status: number, code: string, message: string, errors?: string[], correlationId?: string) {
    super(message);
    this.status = status;
    this.code = code;
    this.errors = errors;
    this.correlationId = correlationId;
  }
}

const REQUEST_TIMEOUT_MS = 30_000;

async function request<T>(method: string, path: string, body?: unknown, signal?: AbortSignal): Promise<T> {
  const controller = new AbortController();
  const timer = setTimeout(() => controller.abort(), REQUEST_TIMEOUT_MS);
  if (signal) {
    signal.addEventListener('abort', () => controller.abort(), { once: true });
  }

  const headers: Record<string, string> = {
    'X-ReelManager-Client': 'web',
    'Accept': 'application/json'
  };
  if (body !== undefined) {
    headers['Content-Type'] = 'application/json';
  }

  try {
    const res = await fetch(path, {
      method,
      headers,
      credentials: 'include',
      cache: 'no-store',
      signal: controller.signal,
      body: body !== undefined ? JSON.stringify(body) : undefined
    });

    const contentType = res.headers.get('content-type') || '';
    const isJson = contentType.includes('json');
    const payload = isJson ? await res.json().catch(() => null) : null;

    if (!res.ok) {
      if (res.status === 401) {
        window.dispatchEvent(new CustomEvent('rm:unauthorized'));
      }
      throw new ApiError(
        res.status,
        payload?.code || 'HTTP_ERROR',
        payload?.detail || payload?.message || payload?.title || `Request failed (${res.status})`,
        payload?.errors,
        payload?.correlationId
      );
    }

    if (payload && typeof payload === 'object' && 'data' in payload) {
      return (payload as ApiEnvelope<T>).data;
    }
    return payload as T;
  } finally {
    clearTimeout(timer);
  }
}

export const api = {
  get: <T>(path: string, signal?: AbortSignal) => request<T>('GET', path, undefined, signal),
  post: <T>(path: string, body?: unknown, signal?: AbortSignal) => request<T>('POST', path, body, signal),
  put: <T>(path: string, body?: unknown, signal?: AbortSignal) => request<T>('PUT', path, body, signal),
  delete: <T>(path: string, signal?: AbortSignal) => request<T>('DELETE', path, undefined, signal)
};

export type ApiErrorKind = 'unreachable' | 'http' | 'invalid';

interface ApiErrorOptions {
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
  cause?: unknown;
}

export class ApiError extends Error {
  readonly kind: ApiErrorKind;
  readonly status: number | undefined;
  readonly detail: string | undefined;
  readonly errors: Record<string, string[]>;

  constructor(kind: ApiErrorKind, title: string, options: ApiErrorOptions = {}) {
    super(title, { cause: options.cause });
    this.name = 'ApiError';
    this.kind = kind;
    this.status = options.status;
    this.detail = options.detail;
    this.errors = options.errors ?? {};
  }
}

export const REQUEST_TIMEOUT_MS = 15_000;

type QueryValue = string | number | undefined;

interface RequestOptions {
  method?: 'GET' | 'POST' | 'PUT' | 'DELETE';
  query?: Record<string, QueryValue>;
  body?: unknown;
  signal?: AbortSignal;
}

function buildUrl(path: string, query: Record<string, QueryValue> = {}): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined && value !== '') params.set(key, String(value));
  }
  const search = params.toString();
  return `/api${path}${search ? `?${search}` : ''}`;
}

function isRecord(value: unknown): value is Record<string, unknown> {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function readValidationErrors(value: unknown): Record<string, string[]> {
  if (!isRecord(value)) return {};
  const result: Record<string, string[]> = {};
  for (const [key, messages] of Object.entries(value)) {
    const list = (Array.isArray(messages) ? messages : [messages]).filter(
      (message): message is string => typeof message === 'string',
    );
    if (list.length > 0) result[key] = list;
  }
  return result;
}

const FALLBACK_TITLES: Record<number, string> = {
  400: 'The API rejected the request',
  404: 'Not found',
  409: 'Conflict with existing data',
  500: 'The API hit an internal error',
};

async function toHttpError(response: Response): Promise<ApiError> {
  const { status } = response;
  let problem: unknown;
  try {
    problem = await response.json();
  } catch {
    problem = undefined;
  }

  if (!isRecord(problem)) {
    // Sent by a proxy or another server. The API's own errors are JSON.
    if (status === 404 || status === 502 || status === 503 || status === 504) {
      return new ApiError('unreachable', 'API not reachable', { status });
    }
    return new ApiError('http', FALLBACK_TITLES[status] ?? `The API answered with status ${status}`, {
      status,
    });
  }

  const title =
    typeof problem.title === 'string' && problem.title
      ? problem.title
      : (FALLBACK_TITLES[status] ?? `The API answered with status ${status}`);
  return new ApiError('http', title, {
    status,
    detail: typeof problem.detail === 'string' ? problem.detail : undefined,
    errors: readValidationErrors(problem.errors),
  });
}

export async function request<T>(path: string, options: RequestOptions = {}): Promise<T> {
  const { method = 'GET', query, body, signal } = options;
  const timeout = AbortSignal.timeout(REQUEST_TIMEOUT_MS);
  const headers: Record<string, string> = { Accept: 'application/json, application/problem+json' };
  if (body !== undefined) headers['Content-Type'] = 'application/json';

  let response: Response;
  let text: string;
  try {
    response = await fetch(buildUrl(path, query), {
      method,
      headers,
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: signal ? AbortSignal.any([signal, timeout]) : timeout,
    });
    if (!response.ok) throw await toHttpError(response);
    text = response.status === 204 ? '' : await response.text();
  } catch (error) {
    if (error instanceof ApiError) throw error;
    if (signal?.aborted) throw error;
    throw new ApiError('unreachable', 'API not reachable', { cause: error });
  }

  if (response.status === 204) return undefined as T;
  try {
    return JSON.parse(text) as T;
  } catch (error) {
    throw new ApiError('invalid', 'Unexpected answer from the API', {
      status: response.status,
      detail: 'The response was not JSON. Check that /api points to the Tavern Board API.',
      cause: error,
    });
  }
}

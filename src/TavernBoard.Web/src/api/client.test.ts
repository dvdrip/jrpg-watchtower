import { http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import { server } from '../test/server.ts';
import { ApiError, request } from './client.ts';

async function failure(promise: Promise<unknown>): Promise<ApiError> {
  const error: unknown = await promise.then(
    () => undefined,
    (reason: unknown) => reason,
  );
  if (!(error instanceof ApiError)) throw new Error('Expected an ApiError');
  return error;
}

describe('request', () => {
  it('sends filters and leaves empty ones out', async () => {
    let search = '';
    server.use(
      http.get('/api/news', ({ request }) => {
        search = new URL(request.url).search;
        return HttpResponse.json([]);
      }),
    );
    await request('/news', { query: { page: 2, search: 'a & b', status: undefined, empty: '' } });
    expect(search).toBe('?page=2&search=a+%26+b');
  });

  it('reads problem details with validation errors', async () => {
    server.use(
      http.post('/api/watchlist', () =>
        HttpResponse.json(
          { title: 'Invalid', detail: 'Check the fields', errors: { Name: ['Too long'] } },
          { status: 400, headers: { 'Content-Type': 'application/problem+json' } },
        ),
      ),
    );
    const error = await failure(request('/watchlist', { method: 'POST', body: {} }));
    expect(error).toMatchObject({
      kind: 'http',
      status: 400,
      message: 'Invalid',
      detail: 'Check the fields',
      errors: { Name: ['Too long'] },
    });
  });

  it('copes with an error that has no problem details', async () => {
    server.use(http.get('/api/jobs', () => new HttpResponse('oops', { status: 500 })));
    expect(await failure(request('/jobs'))).toMatchObject({ kind: 'http', status: 500, errors: {} });
  });

  it('reports a network failure as unreachable', async () => {
    server.use(http.get('/api/jobs', () => HttpResponse.error()));
    expect((await failure(request('/jobs'))).kind).toBe('unreachable');
  });

  it('reports a proxy error as unreachable, but not a 503 from the API', async () => {
    server.use(http.get('/api/jobs', () => new HttpResponse(null, { status: 502 })));
    expect((await failure(request('/jobs'))).kind).toBe('unreachable');
    server.use(http.get('/api/jobs', () => HttpResponse.json({ title: 'Database down' }, { status: 503 })));
    expect(await failure(request('/jobs'))).toMatchObject({ kind: 'http', message: 'Database down' });
  });

  it('reports a 404 as unreachable unless the API sent it', async () => {
    server.use(http.get('/api/jobs', () => new HttpResponse(null, { status: 404 })));
    expect((await failure(request('/jobs'))).kind).toBe('unreachable');
    server.use(http.get('/api/jobs', () => HttpResponse.json({ title: 'Not Found' }, { status: 404 })));
    expect(await failure(request('/jobs'))).toMatchObject({ kind: 'http', status: 404 });
  });

  it('rejects a successful answer that is not JSON', async () => {
    server.use(http.get('/api/jobs', () => HttpResponse.html('<html></html>')));
    expect((await failure(request('/jobs'))).kind).toBe('invalid');
  });

  it('accepts 204', async () => {
    server.use(http.delete('/api/watchlist/1', () => new HttpResponse(null, { status: 204 })));
    await expect(request('/watchlist/1', { method: 'DELETE' })).resolves.toBeUndefined();
  });

  it('does not turn a cancelled request into an API error', async () => {
    server.use(http.get('/api/jobs', () => HttpResponse.json([])));
    const controller = new AbortController();
    controller.abort();
    await expect(request('/jobs', { signal: controller.signal })).rejects.not.toBeInstanceOf(ApiError);
  });
});

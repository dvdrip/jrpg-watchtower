import { screen, waitFor, within } from '@testing-library/react';
import { delay, http, HttpResponse } from 'msw';
import { describe, expect, it } from 'vitest';
import * as data from '../test/data.ts';
import { renderApp } from '../test/render.tsx';
import { server } from '../test/server.ts';

const get = (path: string, body: unknown) => server.use(http.get(`/api${path}`, () => HttpResponse.json(body as object)));

const emptySummary = { ...data.summary, activeSources: 0, activeWatchlistEntries: 0 };

describe.each([
  { view: 'Overview', path: '/', api: '/dashboard/summary', empty: emptySummary, text: 'No failed jobs.' },
  { view: 'Watchlist', path: '/watchlist', api: '/watchlist', empty: [], text: 'Nothing on watch' },
  { view: 'Sources', path: '/sources', api: '/sources', empty: [], text: 'No sources yet' },
  { view: 'News', path: '/news', api: '/news', empty: data.paged([]), text: 'No news items yet' },
  { view: 'Articles', path: '/articles', api: '/articles', empty: data.paged([]), text: 'No articles yet' },
  {
    view: 'Publications',
    path: '/publications',
    api: '/publications',
    empty: data.paged([]),
    text: 'No publications yet',
  },
  { view: 'Jobs', path: '/jobs', api: '/jobs', empty: data.paged([]), text: 'No jobs yet' },
])('$view', ({ view, path, api, empty, text }) => {
  it('shows loading, then the empty state', async () => {
    server.use(
      http.get(`/api${api}`, async () => {
        await delay(30);
        return HttpResponse.json(empty);
      }),
    );
    renderApp(path);
    expect(screen.getByText('Loading…')).toBeInTheDocument();
    expect(await screen.findByText(text)).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: view })).toBeInTheDocument();
  });

  it('says when the API is not reachable and retries', async () => {
    server.use(http.get(`/api${api}`, () => HttpResponse.error()));
    const { user } = renderApp(path);
    expect(await screen.findByRole('alert')).toHaveTextContent('API not reachable');
    get(api, empty);
    await user.click(screen.getByRole('button', { name: 'Try again' }));
    expect(await screen.findByText(text)).toBeInTheDocument();
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });
});

describe('Overview data', () => {
  it('reports all clear and links each stage to its news', async () => {
    get('/dashboard/summary', data.summary);
    renderApp('/');
    expect(await screen.findByText('All clear')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: '2 Researching' })).toHaveAttribute(
      'href',
      '/news?processingStatus=Researching',
    );
  });

  it('lists what needs attention', async () => {
    get('/dashboard/summary', {
      ...data.summary,
      lastSourceCheckAt: new Date(Date.now() - 3 * 3_600_000).toISOString(),
      publicationsByStatus: { ...data.summary.publicationsByStatus, Failed: 1 },
      recentFailures: [data.job],
    });
    renderApp('/');
    const report = await screen.findByRole('region', { name: 'Needs attention' });
    expect(within(report).getByText(/Source checks are late/)).toBeInTheDocument();
    expect(within(report).getByText('1 publication failed')).toBeInTheDocument();
    expect(within(report).getByText('Jobs failed in the last 24 hours')).toBeInTheDocument();
    expect(screen.getByText('Model timed out')).toBeInTheDocument();
  });
});

describe('News', () => {
  it('reads filters from the URL', async () => {
    let query = '';
    server.use(
      http.get('/api/news', ({ request }) => {
        query = new URL(request.url).search;
        return HttpResponse.json(data.paged([data.newsItem], { page: 2, totalCount: 45 }));
      }),
    );
    renderApp('/news?processingStatus=Failed&verificationStatus=Bogus&search=ys&page=2');
    expect(await screen.findByText('21–21 of 45 news items')).toBeInTheDocument();
    expect(query).toBe('?processingStatus=Failed&search=ys&page=2');
    expect(screen.getByLabelText('Stage')).toHaveValue('Failed');
    expect(screen.getByLabelText('Verification')).toHaveValue('');
    expect(screen.getByLabelText('Search titles')).toHaveValue('ys');
  });

  it('writes filters, search and page to the URL', async () => {
    get('/news', data.paged([data.newsItem], { totalCount: 45 }));
    const { user, url } = renderApp('/news');
    await user.click(await screen.findByRole('link', { name: 'Next' }));
    expect(url()).toBe('/news?page=2');
    await user.selectOptions(screen.getByLabelText('Stage'), 'Published');
    expect(url()).toBe('/news?processingStatus=Published');
    await user.type(screen.getByLabelText('Search titles'), ' trails {Enter}');
    expect(url()).toBe('/news?processingStatus=Published&search=trails');
    await user.selectOptions(screen.getByLabelText('Stage'), '');
    expect(url()).toBe('/news?search=trails');
  });

  it('offers to clear filters when nothing matches', async () => {
    get('/news', data.paged([]));
    const { user, url } = renderApp('/news?search=zzz');
    await user.click(await screen.findByRole('link', { name: 'Clear filters' }));
    expect(url()).toBe('/news');
    expect(screen.getByLabelText('Search titles')).toHaveValue('');
  });

  it('handles a page past the end', async () => {
    get('/news', data.paged([], { page: 9, totalCount: 45 }));
    renderApp('/news?page=9');
    expect(await screen.findByRole('link', { name: 'Go to the last page' })).toHaveAttribute('href', '/news?page=3');
  });

  it('shows research and returns to the filtered list', async () => {
    get('/news', data.paged([data.newsItem]));
    get('/news/news-1', data.newsDetail);
    const { user, url } = renderApp('/news?search=sui');
    await user.click(await screen.findByRole('link', { name: 'Suikoden returns' }));
    expect(await screen.findByText('Konami confirmed the game.')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1, name: 'Suikoden returns' })).toHaveFocus();
    expect(screen.getByText('The game is in development.')).toBeInTheDocument();
    expect(screen.getByText('Not confirmed')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Read article' })).toHaveAttribute('href', '/articles/article-1');
    await user.click(within(screen.getByRole('main')).getByRole('link', { name: /News$/ }));
    expect(url()).toBe('/news?search=sui');
  });

  it('only links http addresses', async () => {
    get('/news/news-1', { ...data.newsDetail, originalUrl: 'data:text/html,x' });
    renderApp('/news/news-1');
    expect(await screen.findByText('javascript:alert(1) (unsupported address)')).toBeInTheDocument();
    expect(screen.getByText('data:text/html,x (unsupported address)')).toBeInTheDocument();
    const external = screen.getAllByRole('link').filter((link) => link.hasAttribute('target'));
    expect(external).toHaveLength(3);
    for (const link of external) {
      expect(link.getAttribute('href')).toMatch(/^https:/);
      expect(link).toHaveAttribute('rel', 'noopener noreferrer');
    }
  });

  it('says when an item does not exist', async () => {
    server.use(http.get('/api/news/nope', () => HttpResponse.json({ title: 'Not Found' }, { status: 404 })));
    renderApp('/news/nope');
    expect(await screen.findByRole('heading', { name: 'Not found' })).toBeInTheDocument();
    expect(screen.queryByRole('button', { name: 'Try again' })).not.toBeInTheDocument();
  });
});

describe('Articles', () => {
  it('filters by status', async () => {
    get('/articles', data.paged([data.article]));
    const { user, url } = renderApp('/articles');
    expect(await screen.findByText('Konami confirms a new entry')).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText('Status'), 'Approved');
    expect(url()).toBe('/articles?status=Approved');
  });

  it('shows the Markdown as text with the publication history', async () => {
    get('/articles/article-1', data.articleDetail);
    renderApp('/articles/article-1');
    expect(await screen.findByText(/<img src=x onerror=/)).toBeInTheDocument();
    expect(document.querySelector('img')).toBeNull();
    expect(document.querySelector('a[href^="javascript"]')).toBeNull();
    const history = screen.getByRole('table', { name: 'Publication history' });
    expect(within(history).getByText('Login expired')).toBeInTheDocument();
    expect(within(history).getByRole('link', { name: /Open post/ })).toHaveAttribute(
      'href',
      'https://example.substack.com/p/suikoden',
    );
  });
});

describe('Publications and jobs', () => {
  it('lists publications with their error', async () => {
    get('/publications', data.paged([data.publication]));
    renderApp('/publications?status=Failed');
    expect(await screen.findByText('Login expired')).toBeInTheDocument();
    expect(screen.getByRole('link', { name: 'Suikoden is back' })).toHaveAttribute('href', '/articles/article-1');
  });

  it('filters jobs and shows long errors in full', async () => {
    let query = '';
    const errorMessage = `${'x'.repeat(300)} end of error`;
    server.use(
      http.get('/api/jobs', ({ request }) => {
        query = new URL(request.url).search;
        return HttpResponse.json(data.paged([{ ...data.job, errorMessage }]));
      }),
    );
    const { user } = renderApp('/jobs?jobType=Research');
    expect(await screen.findByText(errorMessage)).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText('Status'), 'Failed');
    await waitFor(() => expect(query).toBe('?jobType=Research&status=Failed&page=1'));
  });
});

it('shows a page for unknown addresses', () => {
  renderApp('/nowhere');
  expect(screen.getByRole('heading', { name: 'Page not found' })).toBeInTheDocument();
});

it('opens and closes the menu', async () => {
  get('/dashboard/summary', data.summary);
  get('/jobs', data.paged([]));
  const { user } = renderApp('/');
  const menu = screen.getByRole('button', { name: 'Menu' });
  await user.click(menu);
  expect(menu).toHaveAttribute('aria-expanded', 'true');
  await user.click(screen.getByRole('link', { name: 'Jobs' }));
  expect(menu).toHaveAttribute('aria-expanded', 'false');
});

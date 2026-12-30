import { screen, waitFor, within } from '@testing-library/react';
import { delay, http, HttpResponse } from 'msw';
import { beforeEach, describe, expect, it } from 'vitest';
import type { UpcomingGame } from '../api/types.ts';
import * as data from '../test/data.ts';
import { renderApp } from '../test/render.tsx';
import { server } from '../test/server.ts';

const get = (path: string, body: unknown) => server.use(http.get(`/api${path}`, () => HttpResponse.json(body as object)));

beforeEach(() => get('/sources', [data.source]));

const emptySummary = { ...data.summary, activeSources: 0, activeWatchlistEntries: 0 };

describe.each([
  { view: 'Overview', path: '/', api: '/dashboard/summary', empty: emptySummary, text: 'No failed jobs.' },
  { view: 'Watchlist', path: '/watchlist', api: '/watchlist', empty: [], text: 'Nothing on watch' },
  {
    view: 'Coming soon',
    path: '/coming-soon',
    api: '/upcoming-games',
    empty: [],
    text: 'No upcoming games yet',
  },
  { view: 'Just released', path: '/just-released', api: '/released-games', empty: [], text: 'No games here yet' },
  { view: 'Already out', path: '/already-out', api: '/released-games', empty: [], text: 'No games here yet' },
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

  it('does not say a record is missing when the list gets a 404', async () => {
    server.use(http.get(`/api${api}`, () => HttpResponse.json({ title: 'Not Found' }, { status: 404 })));
    const { user } = renderApp(path);
    expect(await screen.findByRole('alert')).toHaveTextContent('Could not load this data');
    get(api, empty);
    await user.click(screen.getByRole('button', { name: 'Try again' }));
    expect(await screen.findByText(text)).toBeInTheDocument();
  });
});

describe('Coming soon data', () => {
  const undated: UpcomingGame = {
    ...data.upcomingGame,
    id: 'upcoming-2',
    title: 'The Witcher 4',
    imageUrl: null,
    releaseDate: null,
    releasePrecision: 'Unknown',
    previousReleaseDate: null,
    previousReleasePrecision: 'Unknown',
    releaseChangedAt: null,
    combat: 'Action',
    hasParty: false,
    partyQuote: null,
    partySize: null,
    hasRecruiting: null,
    recruitCount: null,
  };

  it('shows when a game is out and how it plays', async () => {
    get('/upcoming-games', [data.upcomingGame, undated]);
    renderApp('/coming-soon');
    const quest = await screen.findByRole('article', { name: /Romancing SaGa 3/ });
    expect(quest).toHaveTextContent('Feb 4, 2027');
    expect(quest).toHaveTextContent('Was 2027, changed 2 hours ago');
    expect(quest).toHaveTextContent('Turn-based');
    expect(quest).toHaveTextContent('“Recruit over twenty allies”');
    expect(quest).toHaveTextContent('Party4 active, 7 total');
    expect(quest).toHaveTextContent('Recruiting20+ characters');
    expect(within(quest).getByRole('link')).toHaveAttribute('href', 'https://store.steampowered.com/app/4214960');
    expect(quest.querySelector('img')).toHaveAttribute('src', data.upcomingGame.imageUrl);
    const other = screen.getByRole('article', { name: /The Witcher 4/ });
    expect(other.querySelector('img')).toBeNull();
    expect(other).toHaveTextContent('No date yet');
    expect(within(other).getAllByText('Not stated')).toHaveLength(3);
  });

  it('keeps story text and unadvertised totals closed until asked', async () => {
    get('/upcoming-games', [{ ...data.upcomingGame, recruitCount: '14', isRecruitCountSpoiler: true }]);
    const { user } = renderApp('/coming-soon');
    const quest = await screen.findByRole('article', { name: /Romancing/ });
    expect(within(quest).getByText('A full remake.')).not.toBeVisible();
    expect(within(quest).getByText('“Recruit over twenty allies”', { exact: false })).not.toBeVisible();
    await user.click(within(quest).getByText(/^Description/));
    expect(within(quest).getByText('A full remake.')).toBeVisible();

    expect(quest).toHaveTextContent('RecruitingYes');
    expect(quest).not.toHaveTextContent('14');
    await user.click(within(quest).getByRole('button', { name: 'Show total for Romancing SaGa 3' }));
    expect(quest).toHaveTextContent('Recruiting14 characters');
    await user.click(within(quest).getByRole('button', { name: 'Hide total for Romancing SaGa 3' }));
    expect(quest).not.toHaveTextContent('14');
  });

  it('says no only for a game someone checked', async () => {
    get('/upcoming-games', [{ ...undated, partySize: 'Solo', hasRecruiting: false, hasTownBuilding: null }]);
    renderApp('/coming-soon');
    const quest = await screen.findByRole('article', { name: /The Witcher 4/ });
    expect(quest).toHaveTextContent('PartySolo');
    expect(quest).toHaveTextContent('RecruitingNo');
    expect(quest).toHaveTextContent('Town buildingNot stated');
  });

  it('keeps tactical and mixed games under the wider combat filters', async () => {
    const styles = { Classic: 'TurnBased', Tactics: 'TacticalTurnBased', Mixed: 'TurnBasedAndAction', Brawler: 'Action' } as const;
    get(
      '/upcoming-games',
      Object.entries(styles).map(([title, combat]) => ({ ...data.upcomingGame, id: title, title, combat })),
    );
    const { user, url } = renderApp('/coming-soon?combat=TurnBased');
    const titles = () => screen.getAllByRole('article').map((quest) => within(quest).getByRole('heading').textContent.split(' ')[0]);
    await screen.findByLabelText('Combat');
    expect(titles()).toEqual(['Classic', 'Tactics', 'Mixed']);
    await user.selectOptions(screen.getByLabelText('Combat'), 'Action');
    expect(titles()).toEqual(['Mixed', 'Brawler']);
    expect(url()).toBe('/coming-soon?combat=Action');
  });

  it('hides a game and brings it back', async () => {
    let isHidden = false;
    server.use(
      http.get('/api/upcoming-games', () => HttpResponse.json([{ ...data.upcomingGame, isHidden }, undated])),
      http.put('/api/upcoming-games/upcoming-1/hidden', async ({ request }) => {
        ({ isHidden } = (await request.json()) as { isHidden: boolean });
        return new HttpResponse(null, { status: 204 });
      }),
    );
    const { user } = renderApp('/coming-soon');
    await user.click(await screen.findByRole('button', { name: 'Hide Romancing SaGa 3' }));
    await waitFor(() => expect(screen.queryByRole('article', { name: /Romancing/ })).not.toBeInTheDocument());
    await waitFor(() => expect(screen.getByRole('button', { name: /Hide .*Witcher/ })).toHaveFocus());
    await user.click(screen.getByLabelText('Hidden games only'));
    expect(screen.queryByRole('article', { name: /Witcher/ })).not.toBeInTheDocument();
    await user.click(screen.getByRole('button', { name: 'Show Romancing SaGa 3' }));
    expect(await screen.findByText('No hidden games')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus();
  });

  it('says when hiding a game fails', async () => {
    get('/upcoming-games', [data.upcomingGame]);
    server.use(http.put('/api/upcoming-games/upcoming-1/hidden', () => HttpResponse.error()));
    const { user } = renderApp('/coming-soon');
    await user.click(await screen.findByRole('button', { name: 'Hide Romancing SaGa 3' }));
    const quest = screen.getByRole('article', { name: /Romancing/ });
    expect(await within(quest).findByRole('alert')).toHaveTextContent("Couldn't hide Romancing SaGa 3");
  });

  it('filters by combat, party and date', async () => {
    get('/upcoming-games', [data.upcomingGame, undated]);
    const { user } = renderApp('/coming-soon');
    await user.selectOptions(await screen.findByLabelText('Combat'), 'Action');
    expect(screen.getByText(/^1 game,/)).toBeInTheDocument();
    expect(screen.queryByRole('article', { name: /Romancing/ })).not.toBeInTheDocument();
    await user.click(screen.getByLabelText('Party only'));
    expect(screen.getByText('No games match these filters')).toBeInTheDocument();
    await user.selectOptions(screen.getByLabelText('Combat'), '');
    await user.click(screen.getByLabelText('Party only'));
    await user.click(screen.getByLabelText('Has a date'));
    expect(screen.queryByRole('article', { name: /Witcher/ })).not.toBeInTheDocument();
    expect(screen.getByRole('article', { name: /Romancing/ })).toBeInTheDocument();
  });
});

describe('Released games', () => {
  const recent = {
    ...data.releasedGame,
    id: 'released-2',
    title: 'Final Fantasy Resonance',
    releaseDate: '2026-10-22',
    isRecent: true,
    isWishlisted: true,
    reviewPercent: null,
    reviewCount: null,
  };
  beforeEach(() => get('/released-games', [recent, data.releasedGame]));

  it('lists older games with their reviews', async () => {
    renderApp('/already-out');
    const quest = await screen.findByRole('article', { name: 'Metaphor: ReFantazio' });
    expect(within(quest).getByText('Oct 11, 2024')).toBeInTheDocument();
    expect(within(quest).getByText('89% positive from 26,178 reviews')).toBeInTheDocument();
    expect(screen.getAllByRole('article')).toHaveLength(1);
    expect(screen.queryByLabelText('Has a date')).not.toBeInTheDocument();
  });

  it('says so when nothing came out lately', async () => {
    get('/released-games', [data.releasedGame]);
    renderApp('/just-released');
    expect(await screen.findByText('Nothing new in the last 90 days')).toBeInTheDocument();
  });

  it('lists recent releases and marks wishlisted ones', async () => {
    renderApp('/just-released');
    const quest = await screen.findByRole('article', { name: 'Final Fantasy Resonance' });
    expect(within(quest).getByText('On your wishlist')).toBeInTheDocument();
    expect(within(quest).getByText('No reviews yet')).toBeInTheDocument();
    expect(screen.getAllByRole('article')).toHaveLength(1);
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
      publicationsByStatus: { ...data.summary.publicationsByStatus, Failed: 1 },
      recentFailures: [data.job],
    });
    renderApp('/');
    const report = await screen.findByRole('region', { name: 'Needs attention' });
    // The worker retries these itself until the article is marked Failed.
    expect(within(report).queryByText(/publication/)).not.toBeInTheDocument();
    expect(within(report).getByText('Jobs failed in the last 24 hours')).toBeInTheDocument();
    expect(screen.getByText('Model timed out')).toBeInTheDocument();
  });
});

describe('Source checks on Overview', () => {
  const ago = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();
  const stale = { ...data.source, id: 'stale', name: 'Dead feed', lastCheckedAt: ago(100) };

  beforeEach(() => get('/dashboard/summary', data.summary));

  it('names late feeds even when another source was just checked', async () => {
    get('/sources', [
      data.source,
      stale,
      { ...stale, id: 'never', name: 'Old feed', lastCheckedAt: null, createdAt: ago(100) },
      { ...stale, id: 'new', name: 'New feed', lastCheckedAt: null, createdAt: ago(80) },
      { ...stale, id: 'off', name: 'Inactive feed', isActive: false },
      { ...stale, id: 'site', name: 'Plain site', sourceType: 'Website' },
    ]);
    renderApp('/');
    const report = await screen.findByRole('region', { name: 'Needs attention' });
    const links = within(report).getAllByRole('link');
    expect(links.map((link) => link.textContent)).toEqual([
      'Dead feed: check is late',
      'Old feed: never checked',
    ]);
  });

  it('suspects the worker when every feed is late', async () => {
    get('/sources', [stale]);
    renderApp('/');
    expect(await screen.findByText(/Is the worker running/)).toBeInTheDocument();
  });

  it('does not claim all clear without the sources', async () => {
    server.use(
      http.get('/api/sources', async () => {
        await delay(50);
        return HttpResponse.error();
      }),
    );
    renderApp('/');
    expect(await screen.findByText('Checking sources…')).toBeInTheDocument();
    expect(await screen.findByText('Could not load source checks')).toBeInTheDocument();
    expect(screen.queryByText('All clear')).not.toBeInTheDocument();
  });

  it('marks only late feeds on the Sources page', async () => {
    get('/sources', [data.source, stale]);
    renderApp('/sources');
    const row = await screen.findByRole('row', { name: /Dead feed/ });
    expect(within(row).getByText('Late')).toBeInTheDocument();
    expect(screen.getAllByText('Late')).toHaveLength(1);
  });
});

describe('Failed articles', () => {
  it('need attention and link to the filtered list', async () => {
    get('/dashboard/summary', {
      ...data.summary,
      articlesByStatus: { ...data.summary.articlesByStatus, Failed: 1 },
    });
    renderApp('/');
    expect(await screen.findByRole('link', { name: /1 article failed/ })).toHaveAttribute(
      'href',
      '/articles?status=Failed',
    );
  });

  it('count as 0 when the API leaves them out', async () => {
    get('/dashboard/summary', data.summary);
    renderApp('/');
    const row = (await screen.findAllByRole('link', { name: 'Failed' })).find(
      (link) => link.getAttribute('href') === '/articles?status=Failed',
    );
    expect(row?.closest('div')).toHaveTextContent(/^Failed0$/);
    expect(await screen.findByText('All clear')).toBeInTheDocument();
  });

  it('explain how to recover and show the whole error', async () => {
    const lastError = `${'x'.repeat(300)} end of error`;
    get('/articles/article-1', {
      ...data.articleDetail,
      status: 'Failed',
      publications: [{ ...data.publication, lastError }],
    });
    renderApp('/articles/article-1');
    expect(await screen.findByText(/Check Substack first/)).toHaveTextContent('set Articles.Status to 1');
    expect(screen.getByText(lastError)).toBeVisible();
  });

  it('can be filtered', async () => {
    get('/articles', data.paged([{ ...data.article, status: 'Failed', latestPublication: null }]));
    renderApp('/articles?status=Failed');
    expect(await screen.findByRole('cell', { name: 'Failed' })).toBeInTheDocument();
    expect(screen.getByLabelText('Status')).toHaveValue('Failed');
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

  it('applies typed search text along with a filter', async () => {
    get('/news', data.paged([data.newsItem]));
    const { user, url } = renderApp('/news');
    const box = screen.getByLabelText('Search titles');
    await user.type(box, ' ys ');
    await user.selectOptions(screen.getByLabelText('Stage'), 'Published');
    expect(url()).toBe('/news?search=ys&processingStatus=Published');
    expect(box).toHaveValue('ys');
  });

  it('can show only news about watchlist games', async () => {
    let query = '';
    server.use(
      http.get('/api/news', ({ request }) => {
        query = new URL(request.url).search;
        return HttpResponse.json(data.paged([]));
      }),
    );
    const { user, url } = renderApp('/news?page=2');
    await user.click(screen.getByLabelText('My games only'));
    expect(url()).toBe('/news?watchlistOnly=true');
    expect(await screen.findByRole('link', { name: 'watchlist' })).toHaveAttribute('href', '/watchlist');
    expect(query).toBe('?watchlistOnly=true&page=1');
    await user.click(screen.getByLabelText('My games only'));
    expect(url()).toBe('/news');
  });

  it('announces empty results in the same status region', async () => {
    server.use(
      http.get('/api/news', ({ request }) =>
        HttpResponse.json(data.paged(new URL(request.url).searchParams.has('search') ? [] : [data.newsItem])),
      ),
    );
    const { user } = renderApp('/news');
    const status = await screen.findByText('1–1 of 1 news items');
    expect(status).toHaveRole('status');
    await user.type(screen.getByLabelText('Search titles'), 'zzz{Enter}');
    await waitFor(() => expect(status).toHaveTextContent('0 news items'));
    expect(status).toBeInTheDocument();
  });

  it('offers to clear filters when nothing matches', async () => {
    get('/news', data.paged([]));
    const { user, url } = renderApp('/news?search=zzz');
    await user.click(await screen.findByRole('link', { name: 'Clear filters' }));
    expect(url()).toBe('/news');
    expect(screen.getByLabelText('Search titles')).toHaveValue('');
    expect(screen.getByRole('region', { name: 'List of news items' })).toHaveFocus();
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

  it.each(['/news/nope', '/articles/nope'])('says when %s does not exist', async (path) => {
    server.use(http.get(`/api${path}`, () => HttpResponse.json({ title: 'Not Found' }, { status: 404 })));
    renderApp(path);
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
    expect(screen.queryByText(/Check Substack first/)).not.toBeInTheDocument();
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

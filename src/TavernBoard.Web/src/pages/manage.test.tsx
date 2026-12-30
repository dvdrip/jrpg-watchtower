import { screen, waitFor, within } from '@testing-library/react';
import { http, HttpResponse } from 'msw';
import { beforeEach, describe, expect, it } from 'vitest';
import type { NewsSource, WatchlistEntry } from '../api/types.ts';
import * as data from '../test/data.ts';
import { renderApp } from '../test/render.tsx';
import { server } from '../test/server.ts';

const problem = (status: number, body: object) =>
  HttpResponse.json(body, { status, headers: { 'Content-Type': 'application/problem+json' } });

describe('Watchlist', () => {
  let entries: WatchlistEntry[];
  let sent: unknown;

  beforeEach(() => {
    entries = [data.entry];
    sent = undefined;
    server.use(
      http.get('/api/watchlist', () => HttpResponse.json(entries)),
      http.post('/api/watchlist', async ({ request }) => {
        sent = await request.json();
        const created = { ...data.entry, ...(sent as object), id: 'watch-2' };
        entries = [...entries, created];
        return HttpResponse.json(created, { status: 201 });
      }),
      http.put('/api/watchlist/watch-1', async ({ request }) => {
        sent = await request.json();
        entries = [{ ...data.entry, ...(sent as object) }];
        return HttpResponse.json(entries[0]);
      }),
      http.delete('/api/watchlist/watch-1', () => {
        entries = [];
        return new HttpResponse(null, { status: 204 });
      }),
    );
  });

  async function openAdd() {
    const app = renderApp('/watchlist');
    await screen.findByText('Suikoden');
    await app.user.click(screen.getByRole('button', { name: 'Add entry' }));
    return { ...app, dialog: within(screen.getByRole('dialog', { name: 'Add entry' })) };
  }

  it('refreshes the news list after a change', async () => {
    server.use(
      http.get('/api/news', () => HttpResponse.json(data.paged(entries.length > 1 ? [data.newsItem] : []))),
    );
    const { user } = renderApp('/news?watchlistOnly=true');
    await user.click(await screen.findByRole('link', { name: 'watchlist' }));
    await screen.findByText('Suikoden');
    await user.click(screen.getByRole('button', { name: 'Add entry' }));
    await user.type(screen.getByLabelText('Name'), 'Ys');
    await user.click(screen.getByRole('button', { name: 'Save' }));
    await screen.findByText('Ys added.');
    await user.click(screen.getByRole('link', { name: 'News' }));
    await user.click(await screen.findByLabelText('My games only'));
    expect(await screen.findByText('1–1 of 1 news items')).toBeInTheDocument();
  });

  it('adds an entry', async () => {
    const { user, dialog } = await openAdd();
    await user.type(dialog.getByLabelText('Name'), '  Ys  ');
    await user.type(dialog.getByLabelText(/Aliases/), 'Ys X{Enter}{Enter}ys x{Enter}Nordics');
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Ys added.')).toBeInTheDocument();
    expect(sent).toEqual({
      targetType: 'Game',
      name: 'Ys',
      priority: 'Medium',
      aliases: ['Ys X', 'Nordics'],
      excludedTopics: [],
    });
    expect(screen.getByRole('rowheader', { name: 'Ys' })).toBeInTheDocument();
    expect(screen.queryByRole('dialog')).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Add entry' })).toHaveFocus();
  });

  it('checks the name before sending', async () => {
    const { user, dialog } = await openAdd();
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    const name = dialog.getByLabelText('Name');
    expect(name).toHaveAccessibleDescription('Enter a name.');
    expect(name).toBeInvalid();
    expect(name).toHaveFocus();
    expect(sent).toBeUndefined();
  });

  it('shows server validation errors on their fields', async () => {
    server.use(
      http.post('/api/watchlist', () =>
        problem(400, { title: 'Invalid', errors: { Name: ['Name is reserved.'], 'aliases[0]': ['Bad alias.'] } }),
      ),
    );
    const { user, dialog } = await openAdd();
    await user.type(dialog.getByLabelText('Name'), 'Ys');
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    await waitFor(() => expect(dialog.getByLabelText('Name')).toHaveAccessibleDescription('Name is reserved.'));
    expect(dialog.getByLabelText(/Aliases/)).toHaveAccessibleDescription('One per line. Bad alias.');
  });

  it('keeps the form open on a conflict', async () => {
    server.use(
      http.post('/api/watchlist', () => problem(409, { title: 'Conflict', detail: 'Ys is already listed.' })),
    );
    const { user, dialog } = await openAdd();
    await user.type(dialog.getByLabelText('Name'), 'Ys');
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    expect(await dialog.findByRole('alert')).toHaveTextContent('Ys is already listed.');
    expect(dialog.getByLabelText('Name')).toHaveValue('Ys');
  });

  it('edits an entry', async () => {
    const { user } = renderApp('/watchlist');
    await user.click(await screen.findByRole('button', { name: 'Edit Suikoden' }));
    const dialog = within(screen.getByRole('dialog', { name: 'Edit Suikoden' }));
    expect(dialog.getByLabelText(/Aliases/)).toHaveValue('Genso Suikoden');
    await user.selectOptions(dialog.getByLabelText('Priority'), 'Low');
    await user.click(dialog.getByLabelText('Active'));
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Suikoden updated.')).toBeInTheDocument();
    expect(sent).toEqual({
      priority: 'Low',
      isActive: false,
      aliases: ['Genso Suikoden'],
      excludedTopics: ['Pachinko'],
    });
    expect(screen.getByText('Inactive')).toBeInTheDocument();
  });

  it('removes an entry only after confirmation', async () => {
    const { user } = renderApp('/watchlist');
    const remove = await screen.findByRole('button', { name: 'Remove Suikoden' });
    await user.click(remove);
    const cancel = within(screen.getByRole('dialog', { name: 'Remove Suikoden?' })).getByRole('button', {
      name: 'Cancel',
    });
    expect(cancel).toHaveFocus();
    await user.click(cancel);
    expect(entries).toHaveLength(1);
    expect(remove).toHaveFocus();

    await user.click(remove);
    await user.click(within(screen.getByRole('dialog')).getByRole('button', { name: 'Remove' }));
    expect(await screen.findByText('Suikoden removed.')).toBeInTheDocument();
    expect(screen.getByText('Nothing on watch')).toBeInTheDocument();
    expect(screen.getByRole('heading', { level: 1 })).toHaveFocus();
  });

  it('keeps the entry when removal fails', async () => {
    server.use(http.delete('/api/watchlist/watch-1', () => HttpResponse.error()));
    const { user } = renderApp('/watchlist');
    await user.click(await screen.findByRole('button', { name: 'Remove Suikoden' }));
    const dialog = within(screen.getByRole('dialog'));
    await user.click(dialog.getByRole('button', { name: 'Remove' }));
    expect(await dialog.findByRole('alert')).toHaveTextContent('API not reachable');
  });
});

describe('Sources', () => {
  let sources: NewsSource[];
  let sent: unknown;

  beforeEach(() => {
    sources = [data.source];
    sent = undefined;
    server.use(
      http.get('/api/sources', () => HttpResponse.json(sources)),
      http.post('/api/sources', async ({ request }) => {
        sent = await request.json();
        return HttpResponse.json({ ...data.source, ...(sent as object), id: 'source-2' }, { status: 201 });
      }),
      http.put('/api/sources/source-1', async ({ request }) => {
        sent = await request.json();
        sources = [{ ...data.source, ...(sent as object) }];
        return HttpResponse.json(sources[0]);
      }),
    );
  });

  const body = {
    name: 'Gematsu',
    websiteUrl: 'https://www.gematsu.com',
    feedUrl: 'https://www.gematsu.com/feed',
    sourceType: 'Rss',
    reliabilityLevel: 'High',
  };

  it('deactivates a source without losing its other values', async () => {
    const { user } = renderApp('/sources');
    await user.click(await screen.findByRole('button', { name: 'Deactivate Gematsu' }));
    expect(await screen.findByText('Gematsu deactivated.')).toBeInTheDocument();
    expect(sent).toEqual({ ...body, isActive: false });
    expect(screen.getByRole('button', { name: 'Activate Gematsu' })).toBeInTheDocument();
  });

  it('says when a source could not be deactivated', async () => {
    server.use(http.put('/api/sources/source-1', () => problem(404, { title: 'Source not found' })));
    const { user } = renderApp('/sources');
    await user.click(await screen.findByRole('button', { name: 'Deactivate Gematsu' }));
    expect(await screen.findByRole('alert')).toHaveTextContent('Gematsu: Source not found');
  });

  it('edits a source', async () => {
    const { user } = renderApp('/sources');
    await user.click(await screen.findByRole('button', { name: 'Edit Gematsu' }));
    const dialog = within(screen.getByRole('dialog'));
    await user.selectOptions(dialog.getByLabelText('Reliability'), 'Official');
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Gematsu updated.')).toBeInTheDocument();
    expect(sent).toEqual({ ...body, reliabilityLevel: 'Official', isActive: true });
  });

  it('checks addresses and only needs a feed for RSS', async () => {
    const { user } = renderApp('/sources');
    await screen.findByText('Gematsu');
    await user.click(screen.getByRole('button', { name: 'Add source' }));
    const dialog = within(screen.getByRole('dialog'));
    await user.type(dialog.getByLabelText('Name'), 'Falcom');
    await user.type(dialog.getByLabelText('Website address'), 'javascript:alert(1)');
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    expect(dialog.getByLabelText('Website address')).toBeInvalid();
    expect(dialog.getByLabelText('Feed address')).toHaveAccessibleDescription('RSS sources need a feed address.');
    expect(sent).toBeUndefined();

    await user.clear(dialog.getByLabelText('Website address'));
    await user.type(dialog.getByLabelText('Website address'), 'https://www.falcom.co.jp');
    await user.selectOptions(dialog.getByLabelText('Type'), 'Website');
    await user.click(dialog.getByRole('button', { name: 'Save' }));
    expect(await screen.findByText('Falcom added.')).toBeInTheDocument();
    expect(sent).toEqual({
      name: 'Falcom',
      websiteUrl: 'https://www.falcom.co.jp',
      feedUrl: null,
      sourceType: 'Website',
      reliabilityLevel: 'Medium',
    });
  });
});

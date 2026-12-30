import {
  keepPreviousData,
  queryOptions,
  useMutation,
  useQueryClient,
  type QueryKey,
} from '@tanstack/react-query';
import { request } from './client.ts';
import type {
  ArticleDetail,
  ArticleListItem,
  ArticleStatus,
  DashboardSummary,
  Job,
  JobStatus,
  JobType,
  NewsDetail,
  NewsListItem,
  NewsSource,
  Paged,
  ProcessingStatus,
  Publication,
  PublicationStatus,
  SourceCreate,
  SourceUpdate,
  ReleasedGame,
  UpcomingGame,
  VerificationStatus,
  WatchlistCreate,
  WatchlistEntry,
  WatchlistUpdate,
} from './types.ts';

const SUMMARY_KEY: QueryKey = ['summary'];
const WATCHLIST_KEY: QueryKey = ['watchlist'];
const SOURCES_KEY: QueryKey = ['sources'];
const UPCOMING_GAMES_KEY: QueryKey = ['upcoming-games'];
const RELEASED_GAMES_KEY: QueryKey = ['released-games'];

const idPath = (base: string, id: string) => `${base}/${encodeURIComponent(id)}`;

export const summaryQuery = () =>
  queryOptions({
    queryKey: SUMMARY_KEY,
    queryFn: ({ signal }) => request<DashboardSummary>('/dashboard/summary', { signal }),
    refetchInterval: 60_000,
  });

export const watchlistQuery = () =>
  queryOptions({
    queryKey: WATCHLIST_KEY,
    queryFn: ({ signal }) => request<WatchlistEntry[]>('/watchlist', { signal }),
  });

export const upcomingGamesQuery = () =>
  queryOptions({
    queryKey: UPCOMING_GAMES_KEY,
    queryFn: ({ signal }) => request<UpcomingGame[]>('/upcoming-games', { signal }),
  });

export const releasedGamesQuery = () =>
  queryOptions({
    queryKey: RELEASED_GAMES_KEY,
    queryFn: ({ signal }) => request<ReleasedGame[]>('/released-games', { signal }),
  });

export const sourcesQuery = () =>
  queryOptions({
    queryKey: SOURCES_KEY,
    queryFn: ({ signal }) => request<NewsSource[]>('/sources', { signal }),
    refetchInterval: 60_000,
  });

export interface NewsFilters {
  processingStatus?: ProcessingStatus;
  verificationStatus?: VerificationStatus;
  watchlistOnly?: 'true';
  search?: string;
  page: number;
}

export const newsQuery = (filters: NewsFilters) =>
  queryOptions({
    queryKey: ['news', 'list', filters],
    queryFn: ({ signal }) => request<Paged<NewsListItem>>('/news', { query: { ...filters }, signal }),
    placeholderData: keepPreviousData,
  });

export const newsDetailQuery = (id: string) =>
  queryOptions({
    queryKey: ['news', 'detail', id],
    queryFn: ({ signal }) => request<NewsDetail>(idPath('/news', id), { signal }),
  });

export const articlesQuery = (filters: { status?: ArticleStatus; page: number }) =>
  queryOptions({
    queryKey: ['articles', 'list', filters],
    queryFn: ({ signal }) =>
      request<Paged<ArticleListItem>>('/articles', { query: { ...filters }, signal }),
    placeholderData: keepPreviousData,
  });

export const articleDetailQuery = (id: string) =>
  queryOptions({
    queryKey: ['articles', 'detail', id],
    queryFn: ({ signal }) => request<ArticleDetail>(idPath('/articles', id), { signal }),
  });

export const publicationsQuery = (filters: { status?: PublicationStatus; page: number }) =>
  queryOptions({
    queryKey: ['publications', filters],
    queryFn: ({ signal }) =>
      request<Paged<Publication>>('/publications', { query: { ...filters }, signal }),
    placeholderData: keepPreviousData,
  });

export const jobsQuery = (filters: { jobType?: JobType; status?: JobStatus; page: number }) =>
  queryOptions({
    queryKey: ['jobs', filters],
    queryFn: ({ signal }) => request<Paged<Job>>('/jobs', { query: { ...filters }, signal }),
    placeholderData: keepPreviousData,
    refetchInterval: 60_000,
  });

function useRefresh(key: QueryKey) {
  const client = useQueryClient();
  return async () => {
    void client.invalidateQueries({ queryKey: SUMMARY_KEY });
    await client.invalidateQueries({ queryKey: key });
  };
}

// The "My games" news filter depends on the watchlist.
function useRefreshWatchlist() {
  const client = useQueryClient();
  const refresh = useRefresh(WATCHLIST_KEY);
  return () => {
    void client.invalidateQueries({ queryKey: ['news', 'list'] });
    return refresh();
  };
}

export function useSaveWatchlistEntry() {
  const refresh = useRefreshWatchlist();
  return useMutation({
    mutationFn: (input: { id: string; body: WatchlistUpdate } | { id?: undefined; body: WatchlistCreate }) =>
      input.id === undefined
        ? request<WatchlistEntry>('/watchlist', { method: 'POST', body: input.body })
        : request<WatchlistEntry>(idPath('/watchlist', input.id), { method: 'PUT', body: input.body }),
    onSuccess: refresh,
  });
}

export function useRemoveWatchlistEntry() {
  const refresh = useRefreshWatchlist();
  return useMutation({
    mutationFn: (id: string) => request<undefined>(idPath('/watchlist', id), { method: 'DELETE' }),
    onSuccess: refresh,
  });
}

export function useHideGame() {
  const client = useQueryClient();
  return useMutation({
    mutationFn: ({ id, isHidden }: { id: string; isHidden: boolean }) =>
      request<undefined>(`${idPath('/upcoming-games', id)}/hidden`, { method: 'PUT', body: { isHidden } }),
    onSuccess: () =>
      Promise.all([
        client.invalidateQueries({ queryKey: UPCOMING_GAMES_KEY }),
        client.invalidateQueries({ queryKey: RELEASED_GAMES_KEY }),
      ]),
  });
}

export function useSaveSource() {
  const refresh = useRefresh(SOURCES_KEY);
  return useMutation({
    mutationFn: (input: { id: string; body: SourceUpdate } | { id?: undefined; body: SourceCreate }) =>
      input.id === undefined
        ? request<NewsSource>('/sources', { method: 'POST', body: input.body })
        : request<NewsSource>(idPath('/sources', input.id), { method: 'PUT', body: input.body }),
    onSuccess: refresh,
  });
}

import type {
  DashboardSummary,
  NewsDetail,
  NewsListItem,
  NewsSource,
  Paged,
  ReleasedGame,
  UpcomingGame,
  WatchlistEntry,
} from '../api/types.ts';

const minutesAgo = (minutes: number) => new Date(Date.now() - minutes * 60_000).toISOString();

export const paged = <T>(items: T[], extra: Partial<Paged<T>> = {}): Paged<T> => ({
  items,
  page: 1,
  pageSize: 20,
  totalCount: items.length,
  ...extra,
});

export const summary: DashboardSummary = {
  activeWatchlistEntries: 4,
  activeSources: 3,
  totalNewsItems: 128,
  discoveredLast24Hours: 7,
  lastSourceCheckAt: minutesAgo(12),
};

export const entry: WatchlistEntry = {
  id: 'watch-1',
  targetType: 'Franchise',
  name: 'Suikoden',
  description: null,
  priority: 'High',
  isActive: true,
  createdAt: minutesAgo(9000),
  aliases: ['Genso Suikoden'],
  excludedTopics: ['Pachinko'],
};

export const source: NewsSource = {
  id: 'source-1',
  name: 'Gematsu',
  websiteUrl: 'https://www.gematsu.com',
  feedUrl: 'https://www.gematsu.com/feed',
  sourceType: 'Rss',
  isActive: true,
  reliabilityLevel: 'High',
  lastCheckedAt: minutesAgo(12),
  createdAt: minutesAgo(9000),
};

export const newsItem: NewsListItem = {
  id: 'news-1',
  title: 'Suikoden returns',
  originalUrl: 'https://www.gematsu.com/suikoden',
  publishedAt: minutesAgo(90),
  discoveredAt: minutesAgo(80),
  sourceNames: ['Gematsu'],
};

export const newsDetail: NewsDetail = {
  ...newsItem,
  description: 'A new entry was announced.',
  sources: [
    {
      name: 'Gematsu',
      url: 'https://www.gematsu.com/suikoden',
      title: 'Suikoden announced',
      isPrimarySource: true,
      isIndependentConfirmation: false,
    },
  ],
};

export const releasedGame: ReleasedGame = {
  id: 'released-1',
  steamAppId: 2679460,
  title: 'Metaphor: ReFantazio',
  summary: 'Control your destiny.',
  imageUrl: null,
  releaseDate: '2024-10-11',
  isRecent: false,
  isWishlisted: false,
  reviewPercent: 89,
  reviewCount: 26178,
  isEarlyAccess: false,
  combat: 'TurnBased',
  hasParty: true,
  partyQuote: null,
  partySize: null,
  hasRecruiting: null,
  recruitCount: null,
  isRecruitCountSpoiler: false,
  hasTownBuilding: null,
  townBuildingQuote: null,
  players: 'Single-player',
  isHidden: false,
};

export const upcomingGame: UpcomingGame = {
  id: 'upcoming-1',
  steamAppId: 4214960,
  title: 'Romancing SaGa 3',
  summary: 'A full remake.',
  imageUrl: 'https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/4214960/header.jpg',
  releaseDate: '2027-02-04',
  releasePrecision: 'Day',
  previousReleaseDate: '2027-12-31',
  previousReleasePrecision: 'Year',
  releaseChangedAt: minutesAgo(120),
  isEarlyAccess: false,
  combat: 'TurnBased',
  hasParty: true,
  partyQuote: 'Recruit over twenty allies',
  partySize: '4 active, 7 total',
  hasRecruiting: true,
  recruitCount: '20+',
  isRecruitCountSpoiler: false,
  hasTownBuilding: null,
  townBuildingQuote: null,
  players: 'Single-player',
  isHidden: false,
};

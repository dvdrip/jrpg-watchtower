import type {
  ArticleDetail,
  ArticleListItem,
  DashboardSummary,
  Job,
  NewsDetail,
  NewsListItem,
  NewsSource,
  Paged,
  Publication,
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

export const job: Job = {
  id: 'job-1',
  newsItemId: 'news-1',
  newsItemTitle: 'Suikoden returns',
  jobType: 'EditorialEvaluation',
  status: 'Failed',
  startedAt: minutesAgo(60),
  completedAt: minutesAgo(59),
  errorMessage: 'Model timed out',
};

export const summary: DashboardSummary = {
  activeWatchlistEntries: 4,
  activeSources: 3,
  totalNewsItems: 128,
  discoveredLast24Hours: 7,
  newsByProcessingStatus: {
    Discovered: 5,
    Classified: 0,
    Researching: 2,
    ResearchComplete: 0,
    EditorialEvaluation: 0,
    ReadyToWrite: 0,
    ArticleGenerated: 0,
    Publishing: 0,
    Published: 41,
    Failed: 0,
    Ignored: 80,
  },
  newsByVerificationStatus: { Pending: 7, InResearch: 2, Verified: 41, Rejected: 77, Contradictory: 1 },
  articlesByStatus: { Draft: 1, Approved: 0, Publishing: 0, Published: 41, Rejected: 0 },
  publicationsByStatus: { Pending: 0, Publishing: 0, Published: 41, Failed: 0 },
  lastSourceCheckAt: minutesAgo(12),
  recentFailures: [],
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
  category: 'NewGame',
  relevanceScore: 91,
  verificationStatus: 'Verified',
  processingStatus: 'Published',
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
  research: {
    summary: 'Konami confirmed the game.',
    claims: [
      {
        statement: 'The game is in development.',
        isConfirmed: true,
        supportingSourceUrls: ['https://www.konami.com/news'],
      },
      { statement: 'It launches in May.', isConfirmed: false, supportingSourceUrls: ['javascript:alert(1)'] },
    ],
    sources: [{ title: 'Konami', url: 'https://www.konami.com/news' }],
    confidenceScore: 88,
    verificationStatus: 'Verified',
    completedAt: minutesAgo(70),
  },
  articleId: 'article-1',
  jobs: [job],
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

export const publication: Publication = {
  id: 'publication-1',
  articleId: 'article-1',
  articleTitle: 'Suikoden is back',
  platform: 'Substack',
  status: 'Failed',
  externalUrl: null,
  publishedAt: null,
  lastError: 'Login expired',
};

export const article: ArticleListItem = {
  id: 'article-1',
  newsItemId: 'news-1',
  title: 'Suikoden is back',
  subtitle: 'Konami confirms a new entry',
  status: 'Approved',
  writingModel: 'gpt-4.1-mini',
  generatedAt: minutesAgo(50),
  latestPublication: publication,
};

export const articleDetail: ArticleDetail = {
  ...article,
  bodyMarkdown: '# Suikoden\n\n<img src=x onerror="alert(1)"> [link](javascript:alert(1))',
  publications: [
    publication,
    {
      ...publication,
      id: 'publication-2',
      status: 'Published',
      externalUrl: 'https://example.substack.com/p/suikoden',
      publishedAt: minutesAgo(40),
      lastError: null,
    },
  ],
};

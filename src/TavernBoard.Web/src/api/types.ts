// Keep in sync with docs/api-contract.md and Enums.cs.

export const TARGET_TYPES = ['Game', 'Franchise'] as const;
export const PRIORITIES = ['Low', 'Medium', 'High'] as const;
export const SOURCE_TYPES = ['Rss', 'Website', 'SearchProvider'] as const;
export const RELIABILITY_LEVELS = ['Low', 'Medium', 'High', 'Official'] as const;

export type TargetType = (typeof TARGET_TYPES)[number];
export type Priority = (typeof PRIORITIES)[number];
export type SourceType = (typeof SOURCE_TYPES)[number];
export type ReliabilityLevel = (typeof RELIABILITY_LEVELS)[number];

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface DashboardSummary {
  activeWatchlistEntries: number;
  activeSources: number;
  totalNewsItems: number;
  discoveredLast24Hours: number;
  lastSourceCheckAt: string | null;
}

export interface WatchlistEntry {
  id: string;
  targetType: TargetType;
  name: string;
  description: string | null;
  priority: Priority;
  isActive: boolean;
  createdAt: string;
  aliases: string[];
  excludedTopics: string[];
}

export interface WatchlistCreate {
  targetType: TargetType;
  name: string;
  description?: string;
  priority: Priority;
  aliases: string[];
  excludedTopics: string[];
}

export type WatchlistUpdate = Pick<
  WatchlistEntry,
  'priority' | 'isActive' | 'aliases' | 'excludedTopics'
>;

export interface NewsSource {
  id: string;
  name: string;
  websiteUrl: string;
  feedUrl: string | null;
  sourceType: SourceType;
  isActive: boolean;
  reliabilityLevel: ReliabilityLevel;
  lastCheckedAt: string | null;
  createdAt: string;
}

export type SourceCreate = Pick<
  NewsSource,
  'name' | 'websiteUrl' | 'feedUrl' | 'sourceType' | 'reliabilityLevel'
>;
export type SourceUpdate = SourceCreate & Pick<NewsSource, 'isActive'>;

export interface NewsListItem {
  id: string;
  title: string;
  originalUrl: string;
  publishedAt: string | null;
  discoveredAt: string;
  sourceNames: string[];
}

export interface NewsItemSource {
  name: string;
  url: string;
  title: string | null;
  isPrimarySource: boolean;
  isIndependentConfirmation: boolean;
}

export interface NewsDetail extends NewsListItem {
  description: string | null;
  sources: NewsItemSource[];
}

export type ReleasePrecision = 'Unknown' | 'Year' | 'Quarter' | 'Month' | 'Day';

export type CombatStyle = 'NotStated' | 'TurnBased' | 'TacticalTurnBased' | 'Action' | 'TurnBasedAndAction';

export interface ReleasedGame {
  id: string;
  steamAppId: number;
  title: string;
  summary: string;
  imageUrl: string | null;
  releaseDate: string;
  isRecent: boolean;
  isWishlisted: boolean;
  reviewPercent: number | null;
  reviewCount: number | null;
  isEarlyAccess: boolean;
  combat: CombatStyle;
  hasParty: boolean;
  partyQuote: string | null;
  partySize: string | null;
  hasRecruiting: boolean | null;
  recruitCount: string | null;
  isRecruitCountSpoiler: boolean;
  hasTownBuilding: boolean | null;
  townBuildingQuote: string | null;
  players: string;
  isHidden: boolean;
}

export interface UpcomingGame {
  id: string;
  steamAppId: number;
  title: string;
  summary: string;
  imageUrl: string | null;
  releaseDate: string | null;
  releasePrecision: ReleasePrecision;
  previousReleaseDate: string | null;
  previousReleasePrecision: ReleasePrecision;
  releaseChangedAt: string | null;
  isEarlyAccess: boolean;
  combat: CombatStyle;
  hasParty: boolean;
  partyQuote: string | null;
  partySize: string | null;
  hasRecruiting: boolean | null;
  recruitCount: string | null;
  isRecruitCountSpoiler: boolean;
  hasTownBuilding: boolean | null;
  townBuildingQuote: string | null;
  players: string;
  isHidden: boolean;
}

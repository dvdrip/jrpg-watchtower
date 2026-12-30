// Keep in sync with docs/api-contract.md and Enums.cs.

export const TARGET_TYPES = ['Game', 'Franchise'] as const;
export const PRIORITIES = ['Low', 'Medium', 'High'] as const;
export const SOURCE_TYPES = ['Rss', 'Website', 'SearchProvider'] as const;
export const RELIABILITY_LEVELS = ['Low', 'Medium', 'High', 'Official'] as const;
export const VERIFICATION_STATUSES = [
  'Pending',
  'InResearch',
  'Verified',
  'Rejected',
  'Contradictory',
] as const;
export const PROCESSING_STATUSES = [
  'Discovered',
  'Classified',
  'Researching',
  'ResearchComplete',
  'EditorialEvaluation',
  'ReadyToWrite',
  'ArticleGenerated',
  'Publishing',
  'Published',
  'Failed',
  'Ignored',
] as const;
export const ARTICLE_STATUSES = [
  'Draft',
  'Approved',
  'Publishing',
  'Published',
  'Failed',
  'Rejected',
] as const;
export const PUBLICATION_STATUSES = ['Pending', 'Publishing', 'Published', 'Failed'] as const;
export const JOB_TYPES = [
  'Discovery',
  'Classification',
  'Research',
  'EditorialEvaluation',
  'ArticleWriting',
  'Publication',
] as const;
export const JOB_STATUSES = ['Pending', 'Running', 'Succeeded', 'Failed', 'Cancelled'] as const;

export type TargetType = (typeof TARGET_TYPES)[number];
export type Priority = (typeof PRIORITIES)[number];
export type SourceType = (typeof SOURCE_TYPES)[number];
export type ReliabilityLevel = (typeof RELIABILITY_LEVELS)[number];
export type VerificationStatus = (typeof VERIFICATION_STATUSES)[number];
export type ProcessingStatus = (typeof PROCESSING_STATUSES)[number];
export type ArticleStatus = (typeof ARTICLE_STATUSES)[number];
export type PublicationStatus = (typeof PUBLICATION_STATUSES)[number];
export type JobType = (typeof JOB_TYPES)[number];
export type JobStatus = (typeof JOB_STATUSES)[number];

export interface Paged<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface Job {
  id: string;
  newsItemId: string | null;
  newsItemTitle: string | null;
  jobType: JobType;
  status: JobStatus;
  startedAt: string | null;
  completedAt: string | null;
  errorMessage: string | null;
}

export interface DashboardSummary {
  activeWatchlistEntries: number;
  activeSources: number;
  totalNewsItems: number;
  discoveredLast24Hours: number;
  newsByProcessingStatus: Record<ProcessingStatus, number>;
  newsByVerificationStatus: Record<VerificationStatus, number>;
  articlesByStatus: Partial<Record<ArticleStatus, number>>;
  publicationsByStatus: Record<PublicationStatus, number>;
  lastSourceCheckAt: string | null;
  recentFailures: Job[];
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
  category: string;
  relevanceScore: number;
  verificationStatus: VerificationStatus;
  processingStatus: ProcessingStatus;
  sourceNames: string[];
}

export interface NewsItemSource {
  name: string;
  url: string;
  title: string | null;
  isPrimarySource: boolean;
  isIndependentConfirmation: boolean;
}

export interface Research {
  summary: string;
  claims: { statement: string; isConfirmed: boolean; supportingSourceUrls: string[] }[];
  sources: { title: string; url: string }[];
  confidenceScore: number;
  verificationStatus: VerificationStatus;
  completedAt: string | null;
}

export interface NewsDetail extends NewsListItem {
  description: string | null;
  sources: NewsItemSource[];
  research: Research | null;
  articleId: string | null;
  jobs: Job[];
}

export interface Publication {
  id: string;
  articleId: string;
  articleTitle: string;
  platform: string;
  status: PublicationStatus;
  externalUrl: string | null;
  publishedAt: string | null;
  lastError: string | null;
}

export interface ArticleListItem {
  id: string;
  newsItemId: string;
  title: string;
  subtitle: string | null;
  status: ArticleStatus;
  writingModel: string;
  generatedAt: string;
  latestPublication: Publication | null;
}

export interface ArticleDetail extends ArticleListItem {
  bodyMarkdown: string;
  publications: Publication[];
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

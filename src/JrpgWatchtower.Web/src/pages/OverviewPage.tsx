import { useQuery, type UseQueryResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { sourcesQuery, summaryQuery } from '../api/queries.ts';
import {
  ARTICLE_STATUSES,
  PUBLICATION_STATUSES,
  VERIFICATION_STATUSES,
  type DashboardSummary,
  type NewsSource,
  type ProcessingStatus,
} from '../api/types.ts';
import { DataTable } from '../components/DataTable.tsx';
import { Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { Status, StatusTag } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { enumLabel, formatNumber, plural } from '../lib/format.ts';
import { isCheckedSource, isLate } from '../lib/sourceHealth.ts';
import { useNow } from '../lib/useNow.ts';
import { jobColumns } from './jobColumns.tsx';

const DAY_MS = 24 * 60 * 60_000;

const STAGES: ProcessingStatus[] = [
  'Discovered',
  'Classified',
  'Researching',
  'ResearchComplete',
  'EditorialEvaluation',
  'ReadyToWrite',
  'ArticleGenerated',
  'Publishing',
  'Published',
];
const OFF_LINE: ProcessingStatus[] = ['Failed', 'Ignored'];

const failureColumns = jobColumns.filter((column) => column.header !== 'Status');

interface Problem {
  key?: string;
  text: string;
  to: string;
}

function findSourceProblems(sources: NewsSource[], now: number): Problem[] {
  const checked = sources.filter(isCheckedSource);
  if (checked.length === 0) return [{ text: 'No active RSS sources', to: '/sources' }];
  const late = checked.filter((source) => isLate(source, now));
  const problems: Problem[] = late.map((source) => ({
    key: source.id,
    text: source.lastCheckedAt ? `${source.name}: check is late` : `${source.name}: never checked`,
    to: '/sources',
  }));
  if (late.length === checked.length) {
    problems.unshift({ text: 'All source checks are late. Is the worker running?', to: '/sources' });
  }
  return problems;
}

function findProblems(
  summary: DashboardSummary,
  sources: UseQueryResult<NewsSource[]>,
  now: number,
): Problem[] {
  const problems: Problem[] = [];
  const failedNews = summary.newsByProcessingStatus.Failed;
  const failedArticles = summary.articlesByStatus.Failed ?? 0;
  const failedPublications = summary.publicationsByStatus.Failed;

  if (summary.activeWatchlistEntries === 0) {
    problems.push({ text: 'No active watchlist entries', to: '/watchlist' });
  }
  if (summary.activeSources === 0) {
    problems.push({ text: 'No active sources', to: '/sources' });
  } else if (sources.isError) {
    problems.push({ text: 'Could not load source checks', to: '/sources' });
  } else if (sources.data) {
    problems.push(...findSourceProblems(sources.data, now));
  }
  if (failedNews > 0) {
    problems.push({ text: `${plural(failedNews, 'news item')} failed`, to: '/news?processingStatus=Failed' });
  }
  if (failedArticles > 0) {
    problems.push({
      text: `${plural(failedArticles, 'article')} failed. Check Substack before retrying`,
      to: '/articles?status=Failed',
    });
  }
  if (failedPublications > 0) {
    problems.push({
      text: `${plural(failedPublications, 'publication')} failed`,
      to: '/publications?status=Failed',
    });
  }
  const failedToday = summary.recentFailures.some((job) => {
    const time = job.completedAt ?? job.startedAt;
    return time !== null && now - Date.parse(time) < DAY_MS;
  });
  if (failedToday) problems.push({ text: 'Jobs failed in the last 24 hours', to: '/jobs?status=Failed' });
  return problems;
}

function WatchReport({ summary }: { summary: DashboardSummary }) {
  const sources = useQuery(sourcesQuery());
  const problems = findProblems(summary, sources, useNow());
  return (
    <section className="report" aria-labelledby="report-title">
      <div>
        <h2 id="report-title">
          {problems.length > 0 ? (
            <StatusTag tone="bad">Needs attention</StatusTag>
          ) : sources.isPending ? (
            <StatusTag tone="wait">Checking sources…</StatusTag>
          ) : (
            <StatusTag tone="ok">All clear</StatusTag>
          )}
        </h2>
        {problems.length > 0 && (
          <ul>
            {problems.map(({ key, text, to }) => (
              <li key={key ?? text}>
                <Link to={to}>{text}</Link>
              </li>
            ))}
          </ul>
        )}
      </div>
      <dl>
        <dt className="muted">Last source check</dt>
        <dd>
          <Time value={summary.lastSourceCheckAt} empty="Never" />
        </dd>
      </dl>
    </section>
  );
}

function Station({ stage, count }: { stage: ProcessingStatus; count: number }) {
  return (
    <li className={count > 0 ? 'station lit' : 'station'}>
      <Link to={`/news?processingStatus=${stage}`}>
        <span className="station-count">{formatNumber(count)}</span>{' '}
        <span className="station-lamp" aria-hidden="true" />
        <span className="station-name">{enumLabel(stage)}</span>
      </Link>
    </li>
  );
}

function PipelineLine({ counts }: { counts: DashboardSummary['newsByProcessingStatus'] }) {
  return (
    <section aria-labelledby="pipeline-title">
      <h2 id="pipeline-title">News by stage</h2>
      <div className="pipeline">
        <ol className="line">
          {STAGES.map((stage) => (
            <Station key={stage} stage={stage} count={counts[stage]} />
          ))}
        </ol>
        <ul className="line line-off">
          {OFF_LINE.map((stage) => (
            <Station key={stage} stage={stage} count={counts[stage]} />
          ))}
        </ul>
      </div>
    </section>
  );
}

interface LedgerRow {
  key: string;
  label: ReactNode;
  count: number;
  to?: string;
}

function Ledger({ title, rows }: { title: string; rows: LedgerRow[] }) {
  return (
    <section className="ledger">
      <h2>{title}</h2>
      <dl>
        {rows.map(({ key, label, count, to }) => (
          <div key={key}>
            <dt>{to ? <Link to={to}>{label}</Link> : label}</dt>
            <dd>{formatNumber(count)}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

function statusRows<S extends string>(
  statuses: readonly S[],
  counts: Partial<Record<S, number>>,
  path: string,
): LedgerRow[] {
  return statuses.map((status) => ({
    key: status,
    label: <Status value={status} />,
    count: counts[status] ?? 0,
    to: path + status,
  }));
}

function Overview({ summary }: { summary: DashboardSummary }) {
  return (
    <>
      <WatchReport summary={summary} />
      <PipelineLine counts={summary.newsByProcessingStatus} />
      <div className="ledgers">
        <Ledger
          title="On watch"
          rows={[
            { key: 'watchlist', label: 'Active watchlist entries', count: summary.activeWatchlistEntries, to: '/watchlist' },
            { key: 'sources', label: 'Active sources', count: summary.activeSources, to: '/sources' },
            { key: 'news', label: 'News items', count: summary.totalNewsItems, to: '/news' },
            { key: 'today', label: 'Found in the last 24 hours', count: summary.discoveredLast24Hours },
          ]}
        />
        <Ledger
          title="Verification"
          rows={statusRows(VERIFICATION_STATUSES, summary.newsByVerificationStatus, '/news?verificationStatus=')}
        />
        <Ledger
          title="Articles"
          rows={statusRows(ARTICLE_STATUSES, summary.articlesByStatus, '/articles?status=')}
        />
        <Ledger
          title="Publications"
          rows={statusRows(PUBLICATION_STATUSES, summary.publicationsByStatus, '/publications?status=')}
        />
      </div>
      <section aria-labelledby="failures-title">
        <div className="section-header">
          <h2 id="failures-title">Recent failures</h2>
          <Link to="/jobs?status=Failed">All failed jobs</Link>
        </div>
        {summary.recentFailures.length === 0 ? (
          <p className="muted">No failed jobs.</p>
        ) : (
          <DataTable
            caption="Recent failures"
            columns={failureColumns}
            rows={summary.recentFailures}
            rowKey={(job) => job.id}
          />
        )}
      </section>
    </>
  );
}

export function OverviewPage() {
  const query = useQuery(summaryQuery());
  return (
    <Page title="Overview">
      <QueryView query={query}>{(summary) => <Overview summary={summary} />}</QueryView>
    </Page>
  );
}

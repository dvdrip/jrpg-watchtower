import { useQuery, type UseQueryResult } from '@tanstack/react-query';
import { Link } from 'react-router';
import { sourcesQuery, summaryQuery } from '../api/queries.ts';
import type { DashboardSummary, NewsSource } from '../api/types.ts';
import { Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { StatusTag } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { formatNumber } from '../lib/format.ts';
import { isCheckedSource, isLate } from '../lib/sourceHealth.ts';
import { useNow } from '../lib/useNow.ts';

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

function Counts({ summary }: { summary: DashboardSummary }) {
  const rows = [
    { label: 'Active watchlist', count: summary.activeWatchlistEntries, to: '/watchlist' },
    { label: 'Active sources', count: summary.activeSources, to: '/sources' },
    { label: 'News items', count: summary.totalNewsItems, to: '/news' },
    { label: 'Found in the last 24 hours', count: summary.discoveredLast24Hours },
  ];
  return (
    <section className="ledger" aria-labelledby="counts-title">
      <h2 id="counts-title">On watch</h2>
      <dl>
        {rows.map(({ label, count, to }) => (
          <div key={label}>
            <dt>{to ? <Link to={to}>{label}</Link> : label}</dt>
            <dd>{formatNumber(count)}</dd>
          </div>
        ))}
      </dl>
    </section>
  );
}

function Overview({ summary }: { summary: DashboardSummary }) {
  return (
    <>
      <WatchReport summary={summary} />
      <Counts summary={summary} />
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

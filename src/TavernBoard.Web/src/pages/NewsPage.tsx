import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import { newsQuery } from '../api/queries.ts';
import { PROCESSING_STATUSES, VERIFICATION_STATUSES, type NewsListItem } from '../api/types.ts';
import type { Column } from '../components/DataTable.tsx';
import { FilterCheckbox, FilterSelect, SearchBox } from '../components/Filters.tsx';
import { Page } from '../components/Page.tsx';
import { PagedResults } from '../components/PagedResults.tsx';
import { Status } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { enumLabel } from '../lib/format.ts';
import { useFromHere } from '../lib/useFromHere.ts';
import { useListParams } from '../lib/useListParams.ts';
import { useSearchDraft } from '../lib/useSearchDraft.ts';

const FILTERS = {
  processingStatus: PROCESSING_STATUSES,
  verificationStatus: VERIFICATION_STATUSES,
  watchlistOnly: ['true'],
} as const;

export function NewsPage() {
  const { filters, search, page, setFilters } = useListParams(FILTERS);
  const [draft, setDraft] = useSearchDraft(search);
  const applyFilters = (changes: Record<string, string> = {}) =>
    setFilters({ search: draft.trim(), ...changes });
  const query = useQuery(newsQuery({ ...filters, search: search || undefined, page }));
  const from = useFromHere();

  const columns: Column<NewsListItem>[] = [
    {
      header: 'Title',
      className: 'col-wide',
      cell: (item) => (
        <>
          <Link to={`/news/${item.id}`} state={from}>
            {item.title.trim() || 'Untitled'}
          </Link>
          <p className="sub">{item.sourceNames.join(', ')}</p>
        </>
      ),
    },
    { header: 'Stage', cell: (item) => <Status value={item.processingStatus} /> },
    { header: 'Verification', cell: (item) => <Status value={item.verificationStatus} /> },
    { header: 'Category', cell: (item) => enumLabel(item.category) },
    {
      header: 'Relevance',
      className: 'col-number',
      // The score is 0 until the item is classified.
      cell: (item) =>
        item.processingStatus === 'Discovered' ? (
          <span className="muted">Not scored</span>
        ) : (
          item.relevanceScore
        ),
    },
    { header: 'Published', cell: (item) => <Time value={item.publishedAt} empty="Unknown" /> },
  ];

  return (
    <Page title="News">
      <div className="filters">
        <SearchBox
          label="Search titles"
          value={draft}
          onChange={setDraft}
          onSearch={() => applyFilters()}
        />
        <FilterSelect
          label="Stage"
          value={filters.processingStatus}
          options={PROCESSING_STATUSES}
          onChange={(processingStatus) => applyFilters({ processingStatus })}
        />
        <FilterSelect
          label="Verification"
          value={filters.verificationStatus}
          options={VERIFICATION_STATUSES}
          onChange={(verificationStatus) => applyFilters({ verificationStatus })}
        />
        <FilterCheckbox
          label="My games only"
          checked={filters.watchlistOnly === 'true'}
          onChange={(checked) => applyFilters({ watchlistOnly: checked ? 'true' : '' })}
        />
      </div>
      <PagedResults
        noun="news items"
        query={query}
        columns={columns}
        rowKey={(item) => item.id}
        filtered={search !== '' || Object.keys(filters).length > 0}
        filteredHint={
          filters.watchlistOnly && (
            <>
              My games only shows news that matches an active entry on your{' '}
              <Link to="/watchlist">watchlist</Link>.
            </>
          )
        }
        emptyText="News appears after the worker checks your sources."
      />
    </Page>
  );
}

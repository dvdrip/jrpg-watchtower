import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import { articlesQuery } from '../api/queries.ts';
import { ARTICLE_STATUSES, type ArticleListItem } from '../api/types.ts';
import type { Column } from '../components/DataTable.tsx';
import { FilterSelect } from '../components/Filters.tsx';
import { Page } from '../components/Page.tsx';
import { PagedResults } from '../components/PagedResults.tsx';
import { Status } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { useFromHere } from '../lib/useFromHere.ts';
import { useListParams } from '../lib/useListParams.ts';

const FILTERS = { status: ARTICLE_STATUSES };

export function ArticlesPage() {
  const { filters, page, setFilters } = useListParams(FILTERS);
  const query = useQuery(articlesQuery({ ...filters, page }));
  const from = useFromHere();

  const columns: Column<ArticleListItem>[] = [
    {
      header: 'Article',
      className: 'col-wide',
      cell: (article) => (
        <>
          <Link to={`/articles/${article.id}`} state={from}>
            {article.title.trim() || 'Untitled'}
          </Link>
          {article.subtitle && <p className="sub">{article.subtitle}</p>}
        </>
      ),
    },
    { header: 'Status', cell: (article) => <Status value={article.status} /> },
    {
      header: 'Latest publication',
      cell: ({ latestPublication }) =>
        latestPublication ? (
          <>
            <Status value={latestPublication.status} />{' '}
            <span className="muted">{latestPublication.platform}</span>
          </>
        ) : (
          <span className="muted">None</span>
        ),
    },
    { header: 'Model', className: 'col-wide', cell: (article) => article.writingModel },
    { header: 'Written', cell: (article) => <Time value={article.generatedAt} /> },
  ];

  return (
    <Page title="Articles">
      <div className="filters">
        <FilterSelect
          label="Status"
          value={filters.status}
          options={ARTICLE_STATUSES}
          onChange={(status) => setFilters({ status })}
        />
      </div>
      <PagedResults
        noun="articles"
        query={query}
        columns={columns}
        rowKey={(article) => article.id}
        filtered={Object.keys(filters).length > 0}
        emptyText="Articles are written once a story is verified."
      />
    </Page>
  );
}

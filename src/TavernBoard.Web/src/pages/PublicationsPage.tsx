import { useQuery } from '@tanstack/react-query';
import { Link } from 'react-router';
import { publicationsQuery } from '../api/queries.ts';
import { PUBLICATION_STATUSES, type Publication } from '../api/types.ts';
import type { Column } from '../components/DataTable.tsx';
import { FilterSelect } from '../components/Filters.tsx';
import { Page } from '../components/Page.tsx';
import { PagedResults } from '../components/PagedResults.tsx';
import { useListParams } from '../lib/useListParams.ts';
import { publicationColumns } from './publicationColumns.tsx';

const FILTERS = { status: PUBLICATION_STATUSES };

const columns: Column<Publication>[] = [
  {
    header: 'Article',
    className: 'col-wide',
    cell: (publication) => (
      <Link to={`/articles/${publication.articleId}`}>{publication.articleTitle.trim() || 'Untitled'}</Link>
    ),
  },
  ...publicationColumns,
];

export function PublicationsPage() {
  const { filters, page, setFilters } = useListParams(FILTERS);
  const query = useQuery(publicationsQuery({ ...filters, page }));
  return (
    <Page title="Publications">
      <div className="filters">
        <FilterSelect
          label="Status"
          value={filters.status}
          options={PUBLICATION_STATUSES}
          onChange={(status) => setFilters({ status })}
        />
      </div>
      <PagedResults
        noun="publications"
        query={query}
        columns={columns}
        rowKey={(publication) => publication.id}
        filtered={Object.keys(filters).length > 0}
        emptyText="Publications appear when the worker posts an article."
      />
    </Page>
  );
}

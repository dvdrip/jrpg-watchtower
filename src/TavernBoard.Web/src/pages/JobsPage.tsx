import { useQuery } from '@tanstack/react-query';
import { jobsQuery } from '../api/queries.ts';
import { JOB_STATUSES, JOB_TYPES } from '../api/types.ts';
import { FilterSelect } from '../components/Filters.tsx';
import { Page } from '../components/Page.tsx';
import { PagedResults } from '../components/PagedResults.tsx';
import { useListParams } from '../lib/useListParams.ts';
import { jobColumns } from './jobColumns.tsx';

const FILTERS = { jobType: JOB_TYPES, status: JOB_STATUSES };

export function JobsPage() {
  const { filters, page, setFilters } = useListParams(FILTERS);
  const query = useQuery(jobsQuery({ ...filters, page }));
  return (
    <Page title="Jobs">
      <div className="filters">
        <FilterSelect
          label="Type"
          value={filters.jobType}
          options={JOB_TYPES}
          onChange={(jobType) => setFilters({ jobType })}
        />
        <FilterSelect
          label="Status"
          value={filters.status}
          options={JOB_STATUSES}
          onChange={(status) => setFilters({ status })}
        />
      </div>
      <PagedResults
        noun="jobs"
        query={query}
        columns={jobColumns}
        rowKey={(job) => job.id}
        filtered={Object.keys(filters).length > 0}
        emptyText="Jobs appear once the worker runs."
      />
    </Page>
  );
}

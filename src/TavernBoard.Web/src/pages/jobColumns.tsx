import { Link } from 'react-router';
import type { Job } from '../api/types.ts';
import type { Column } from '../components/DataTable.tsx';
import { ErrorText } from '../components/ErrorText.tsx';
import { Status } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { enumLabel } from '../lib/format.ts';

export const jobColumns: Column<Job>[] = [
  { header: 'Job', cell: (job) => enumLabel(job.jobType) },
  { header: 'Status', cell: (job) => <Status value={job.status} /> },
  {
    header: 'News item',
    className: 'col-wide',
    cell: (job) =>
      job.newsItemId ? (
        <Link to={`/news/${job.newsItemId}`}>{job.newsItemTitle?.trim() || 'Untitled'}</Link>
      ) : (
        <span className="muted">None</span>
      ),
  },
  { header: 'Started', cell: (job) => <Time value={job.startedAt} /> },
  { header: 'Finished', cell: (job) => <Time value={job.completedAt} /> },
  { header: 'Error', className: 'col-wide', cell: (job) => <ErrorText text={job.errorMessage} /> },
];

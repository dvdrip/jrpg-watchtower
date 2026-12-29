import type { Publication } from '../api/types.ts';
import type { Column } from '../components/DataTable.tsx';
import { ErrorText } from '../components/ErrorText.tsx';
import { ExternalLink } from '../components/ExternalLink.tsx';
import { Status } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';

const columns = (fullErrors: boolean): Column<Publication>[] => [
  { header: 'Platform', className: 'col-wide', cell: (publication) => publication.platform },
  { header: 'Status', cell: (publication) => <Status value={publication.status} /> },
  { header: 'Published', cell: (publication) => <Time value={publication.publishedAt} /> },
  {
    header: 'Post',
    cell: (publication) =>
      publication.externalUrl ? (
        <ExternalLink href={publication.externalUrl}>Open post</ExternalLink>
      ) : (
        <span className="muted">None</span>
      ),
  },
  {
    header: 'Last error',
    className: 'col-wide',
    cell: (publication) => <ErrorText text={publication.lastError} full={fullErrors} />,
  },
];

export const publicationColumns = columns(false);
export const publicationColumnsWithFullErrors = columns(true);

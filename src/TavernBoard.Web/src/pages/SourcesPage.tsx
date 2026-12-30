import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { sourcesQuery, useSaveSource } from '../api/queries.ts';
import type { NewsSource } from '../api/types.ts';
import { DataTable, type Column } from '../components/DataTable.tsx';
import { ExternalLink } from '../components/ExternalLink.tsx';
import { EmptyState, Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { ActiveStatus, StatusTag } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { enumLabel } from '../lib/format.ts';
import { toFormErrors } from '../lib/formErrors.ts';
import { isLate } from '../lib/sourceHealth.ts';
import { useNow } from '../lib/useNow.ts';
import { SourceDialog } from './SourceDialog.tsx';

export function SourcesPage() {
  const query = useQuery(sourcesQuery());
  const toggle = useSaveSource();
  const now = useNow();
  const [dialog, setDialog] = useState<{ source?: NewsSource } | null>(null);
  const [message, setMessage] = useState('');
  const [toggleError, setToggleError] = useState('');

  const open = (source?: NewsSource) => {
    setMessage('');
    setToggleError('');
    setDialog({ source });
  };

  const toggleActive = (source: NewsSource) => {
    const { id, name, websiteUrl, feedUrl, sourceType, reliabilityLevel, isActive } = source;
    setMessage('');
    setToggleError('');
    toggle.mutate(
      { id, body: { name, websiteUrl, feedUrl, sourceType, reliabilityLevel, isActive: !isActive } },
      {
        onSuccess: () => setMessage(`${name} ${isActive ? 'deactivated' : 'activated'}.`),
        onError: (error) => setToggleError(`${name}: ${toFormErrors(error, []).form.join(' ')}`),
      },
    );
  };

  const columns: Column<NewsSource>[] = [
    { header: 'Name', className: 'col-wide', cell: (source) => source.name },
    { header: 'State', cell: (source) => <ActiveStatus active={source.isActive} /> },
    { header: 'Type', cell: (source) => enumLabel(source.sourceType) },
    { header: 'Reliability', cell: (source) => source.reliabilityLevel },
    {
      header: 'Last checked',
      cell: (source) => (
        <>
          <Time value={source.lastCheckedAt} empty="Never" />
          {isLate(source, now) && (
            <div>
              <StatusTag tone="warn">Late</StatusTag>
            </div>
          )}
        </>
      ),
    },
    {
      header: 'Addresses',
      className: 'col-wide',
      cell: (source) => (
        <ul className="links">
          <li>
            <ExternalLink href={source.websiteUrl}>Website</ExternalLink>
          </li>
          {source.feedUrl && (
            <li>
              <ExternalLink href={source.feedUrl}>Feed</ExternalLink>
            </li>
          )}
        </ul>
      ),
    },
    {
      header: 'Actions',
      cell: (source) => (
        <div className="row-actions">
          <button
            type="button"
            className="button button-small"
            aria-label={`Edit ${source.name}`}
            onClick={() => open(source)}
          >
            Edit
          </button>
          <button
            type="button"
            className="button button-small"
            aria-label={`${source.isActive ? 'Deactivate' : 'Activate'} ${source.name}`}
            aria-disabled={toggle.isPending}
            onClick={() => {
              if (!toggle.isPending) toggleActive(source);
            }}
          >
            {source.isActive ? 'Deactivate' : 'Activate'}
          </button>
        </div>
      ),
    },
  ];

  return (
    <Page
      title="Sources"
      actions={
        <button type="button" className="button button-primary" onClick={() => open()}>
          Add source
        </button>
      }
    >
      <p className="saved" role="status">
        {message}
      </p>
      {toggleError && (
        <div className="notice notice-bad" role="alert">
          <p>{toggleError}</p>
        </div>
      )}
      <QueryView query={query}>
        {(sources) =>
          sources.length === 0 ? (
            <EmptyState title="No sources yet">
              <p>Add an RSS feed for the worker to check.</p>
            </EmptyState>
          ) : (
            <DataTable
              caption="News sources"
              columns={columns}
              rows={sources}
              rowKey={(source) => source.id}
            />
          )
        }
      </QueryView>
      {dialog && (
        <SourceDialog
          source={dialog.source}
          onClose={() => setDialog(null)}
          onDone={(text) => {
            setDialog(null);
            setMessage(text);
          }}
        />
      )}
    </Page>
  );
}

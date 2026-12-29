import { useQuery } from '@tanstack/react-query';
import { useState } from 'react';
import { useRemoveWatchlistEntry, watchlistQuery } from '../api/queries.ts';
import type { WatchlistEntry } from '../api/types.ts';
import { DataTable, type Column } from '../components/DataTable.tsx';
import { Dialog } from '../components/Dialog.tsx';
import { DialogForm } from '../components/Form.tsx';
import { EmptyState, Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { ActiveStatus } from '../components/StatusTag.tsx';
import { toFormErrors } from '../lib/formErrors.ts';
import { WatchlistDialog } from './WatchlistDialog.tsx';

type OpenDialog = { kind: 'add' } | { kind: 'edit' | 'remove'; entry: WatchlistEntry };

interface RemoveDialogProps {
  entry: WatchlistEntry;
  onClose: () => void;
  onDone: (message: string) => void;
}

function RemoveDialog({ entry, onClose, onDone }: RemoveDialogProps) {
  const remove = useRemoveWatchlistEntry();
  const [errors, setErrors] = useState<{ form: string[] }>({ form: [] });
  return (
    <Dialog title={`Remove ${entry.name}?`} busy={remove.isPending} onClose={onClose}>
      <DialogForm
        errors={errors}
        saving={remove.isPending}
        submitLabel="Remove"
        danger
        onCancel={onClose}
        onSubmit={() =>
          remove.mutate(entry.id, {
            onSuccess: () => onDone(`${entry.name} removed.`),
            onError: (error) => setErrors(toFormErrors(error, [])),
          })
        }
      >
        <p>Its aliases and excluded topics are deleted. Collected news stays.</p>
      </DialogForm>
    </Dialog>
  );
}

function ItemList({ items }: { items: string[] }) {
  return items.length > 0 ? items.join(', ') : <span className="muted">None</span>;
}

export function WatchlistPage() {
  const query = useQuery(watchlistQuery());
  const [dialog, setDialog] = useState<OpenDialog | null>(null);
  const [message, setMessage] = useState('');

  const open = (next: OpenDialog) => {
    setMessage('');
    setDialog(next);
  };
  const close = () => setDialog(null);
  const done = (text: string) => {
    setDialog(null);
    setMessage(text);
  };

  const columns: Column<WatchlistEntry>[] = [
    {
      header: 'Name',
      className: 'col-wide',
      cell: (entry) => (
        <>
          {entry.name}
          {entry.description && <p className="sub">{entry.description}</p>}
        </>
      ),
    },
    { header: 'Type', cell: (entry) => entry.targetType },
    { header: 'Priority', cell: (entry) => entry.priority },
    { header: 'State', cell: (entry) => <ActiveStatus active={entry.isActive} /> },
    { header: 'Aliases', className: 'col-wide', cell: (entry) => <ItemList items={entry.aliases} /> },
    {
      header: 'Excluded topics',
      className: 'col-wide',
      cell: (entry) => <ItemList items={entry.excludedTopics} />,
    },
    {
      header: 'Actions',
      cell: (entry) => (
        <div className="row-actions">
          <button
            type="button"
            className="button button-small"
            aria-label={`Edit ${entry.name}`}
            onClick={() => open({ kind: 'edit', entry })}
          >
            Edit
          </button>
          <button
            type="button"
            className="button button-small"
            aria-label={`Remove ${entry.name}`}
            onClick={() => open({ kind: 'remove', entry })}
          >
            Remove
          </button>
        </div>
      ),
    },
  ];

  return (
    <Page
      title="Watchlist"
      actions={
        <button type="button" className="button button-primary" onClick={() => open({ kind: 'add' })}>
          Add entry
        </button>
      }
    >
      <p className="saved" role="status">
        {message}
      </p>
      <QueryView query={query}>
        {(entries) =>
          entries.length === 0 ? (
            <EmptyState title="Nothing on watch">
              <p>Add a game or franchise to follow.</p>
            </EmptyState>
          ) : (
            <DataTable caption="Watchlist" columns={columns} rows={entries} rowKey={(entry) => entry.id} />
          )
        }
      </QueryView>
      {dialog?.kind === 'add' && <WatchlistDialog onClose={close} onDone={done} />}
      {dialog?.kind === 'edit' && <WatchlistDialog entry={dialog.entry} onClose={close} onDone={done} />}
      {dialog?.kind === 'remove' && <RemoveDialog entry={dialog.entry} onClose={close} onDone={done} />}
    </Page>
  );
}

import { ApiError } from '../api/client.ts';

interface ErrorStateProps {
  error: Error;
  onRetry: () => void;
  retrying: boolean;
  /** The page shows one record, so a 404 means that record is gone. */
  singleRecord?: boolean | undefined;
}

function describe(error: Error, singleRecord = false): { title: string; detail: string } {
  if (!(error instanceof ApiError)) {
    return { title: 'Something went wrong', detail: 'Could not load this data.' };
  }
  if (error.kind === 'unreachable') {
    return { title: 'API not reachable', detail: 'Check that the Tavern Board API is running.' };
  }
  if (error.status === 404 && !singleRecord) {
    return {
      title: 'Could not load this data',
      detail: 'The Tavern Board API did not recognize the request. Check that it is up to date.',
    };
  }
  const validation = Object.values(error.errors).flat().join(' ');
  return { title: error.message, detail: [error.detail, validation].filter(Boolean).join(' ') };
}

export function ErrorState({ error, onRetry, retrying, singleRecord }: ErrorStateProps) {
  if (singleRecord && error instanceof ApiError && error.kind === 'http' && error.status === 404) {
    return (
      <div className="state state-error" role="alert">
        <h2>Not found</h2>
        <p>This record does not exist.</p>
      </div>
    );
  }
  const { title, detail } = describe(error, singleRecord);
  return (
    <div className="state state-error" role="alert">
      <h2>{title}</h2>
      {detail && <p>{detail}</p>}
      <button type="button" className="button" onClick={onRetry} disabled={retrying}>
        {retrying ? 'Trying again…' : 'Try again'}
      </button>
    </div>
  );
}

export function RefreshWarning({ error, onRetry, retrying, singleRecord }: ErrorStateProps) {
  return (
    <div className="notice" role="alert">
      <p>
        <strong>{describe(error, singleRecord).title}.</strong> Showing the last data received.
      </p>
      <button type="button" className="button button-small" onClick={onRetry} disabled={retrying}>
        {retrying ? 'Trying again…' : 'Try again'}
      </button>
    </div>
  );
}

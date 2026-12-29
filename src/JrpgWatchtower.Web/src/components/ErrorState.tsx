import { ApiError } from '../api/client.ts';

interface ErrorStateProps {
  error: Error;
  onRetry: () => void;
  retrying: boolean;
}

function describe(error: Error): { title: string; detail: string } {
  if (!(error instanceof ApiError)) {
    return { title: 'Something went wrong', detail: 'Could not load this data.' };
  }
  if (error.kind === 'unreachable') {
    return { title: 'API not reachable', detail: 'Check that the Tavern Board API is running.' };
  }
  const validation = Object.values(error.errors).flat().join(' ');
  return { title: error.message, detail: [error.detail, validation].filter(Boolean).join(' ') };
}

export function ErrorState({ error, onRetry, retrying }: ErrorStateProps) {
  if (error instanceof ApiError && error.status === 404) {
    return (
      <div className="state state-error" role="alert">
        <h2>Not found</h2>
        <p>This record does not exist.</p>
      </div>
    );
  }
  const { title, detail } = describe(error);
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

export function RefreshWarning({ error, onRetry, retrying }: ErrorStateProps) {
  return (
    <div className="notice" role="alert">
      <p>
        <strong>{describe(error).title}.</strong> Showing the last data received.
      </p>
      <button type="button" className="button button-small" onClick={onRetry} disabled={retrying}>
        {retrying ? 'Trying again…' : 'Try again'}
      </button>
    </div>
  );
}

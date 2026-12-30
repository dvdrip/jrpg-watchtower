import type { UseQueryResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { ErrorState, RefreshWarning } from './ErrorState.tsx';

interface QueryViewProps<T> {
  query: UseQueryResult<T>;
  children: (data: T) => ReactNode;
}

export function QueryView<T>({ query, children }: QueryViewProps<T>) {
  const retry = () => void query.refetch();

  if (query.data === undefined) {
    if (query.isError) {
      return <ErrorState error={query.error} onRetry={retry} retrying={query.isFetching} />;
    }
    return (
      <p className="state muted" role="status">
        Loading…
      </p>
    );
  }
  return (
    <>
      {query.isError && (
        <RefreshWarning error={query.error} onRetry={retry} retrying={query.isFetching} />
      )}
      <div aria-busy={query.isPlaceholderData} className={query.isPlaceholderData ? 'stale' : undefined}>
        {children(query.data)}
      </div>
    </>
  );
}

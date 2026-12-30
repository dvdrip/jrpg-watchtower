import type { UseQueryResult } from '@tanstack/react-query';
import type { ReactNode } from 'react';
import { Link, useLocation } from 'react-router';
import type { Paged } from '../api/types.ts';
import { formatNumber } from '../lib/format.ts';
import { DataTable, type Column } from './DataTable.tsx';
import { EmptyState } from './Page.tsx';
import { QueryView } from './QueryView.tsx';

function focusResults() {
  document.getElementById('results')?.focus();
}

function countText({ items, page, pageSize, totalCount }: Paged<unknown>, noun: string): string {
  if (totalCount === 0) return `0 ${noun}`;
  const total = `${formatNumber(totalCount)} ${noun}`;
  if (items.length === 0) return `0 of ${total}`;
  const first = (page - 1) * pageSize + 1;
  return `${formatNumber(first)}–${formatNumber(first + items.length - 1)} of ${total}`;
}

function PageLink({ page, label }: { page: number; label: string }) {
  const params = new URLSearchParams(useLocation().search);
  if (page > 1) params.set('page', String(page));
  else params.delete('page');
  return (
    <Link to={{ search: params.toString() }} onClick={focusResults}>
      {label}
    </Link>
  );
}

interface PagedResultsProps<T> {
  noun: string;
  query: UseQueryResult<Paged<T>>;
  columns: Column<T>[];
  rowKey: (row: T) => string;
  filtered: boolean;
  filteredHint?: ReactNode;
  emptyText: string;
}

export function PagedResults<T>({
  noun,
  query,
  columns,
  rowKey,
  filtered,
  filteredHint,
  emptyText,
}: PagedResultsProps<T>) {
  return (
    <section id="results" tabIndex={-1} aria-label={`List of ${noun}`} className="results">
      <p className="muted" role="status">
        {query.data && countText(query.data, noun)}
      </p>
      <QueryView query={query}>
        {({ items, page, pageSize, totalCount }) => {
          if (totalCount === 0) {
            return filtered ? (
              <EmptyState title={`No matching ${noun}`}>
                {filteredHint && <p>{filteredHint}</p>}
                <p>
                  <Link to={{ search: '' }} onClick={focusResults}>
                    Clear filters
                  </Link>
                </p>
              </EmptyState>
            ) : (
              <EmptyState title={`No ${noun} yet`}>
                <p>{emptyText}</p>
              </EmptyState>
            );
          }
          const lastPage = Math.max(1, Math.ceil(totalCount / pageSize));
          if (items.length === 0) {
            return (
              <EmptyState title={`There is no page ${formatNumber(page)}`}>
                <p>
                  <PageLink page={lastPage} label="Go to the last page" />
                </p>
              </EmptyState>
            );
          }
          return (
            <>
              <DataTable caption={`List of ${noun}`} columns={columns} rows={items} rowKey={rowKey} />
              {lastPage > 1 && (
                <nav className="pager" aria-label="Pages">
                  {page > 1 ? (
                    <PageLink page={page - 1} label="Previous" />
                  ) : (
                    <span className="muted">Previous</span>
                  )}
                  <span>
                    Page {formatNumber(page)} of {formatNumber(lastPage)}
                  </span>
                  {page < lastPage ? (
                    <PageLink page={page + 1} label="Next" />
                  ) : (
                    <span className="muted">Next</span>
                  )}
                </nav>
              )}
            </>
          );
        }}
      </QueryView>
    </section>
  );
}

import { useQuery } from '@tanstack/react-query';
import { useParams } from 'react-router';
import { newsDetailQuery } from '../api/queries.ts';
import type { NewsDetail, NewsItemSource } from '../api/types.ts';
import { BackLink } from '../components/BackLink.tsx';
import { DataTable, type Column } from '../components/DataTable.tsx';
import { ExternalLink } from '../components/ExternalLink.tsx';
import { Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { Time } from '../components/Time.tsx';

const sourceColumns: Column<NewsItemSource>[] = [
  { header: 'Source', cell: (source) => source.name },
  {
    header: 'Role',
    cell: (source) =>
      [source.isPrimarySource && 'Primary', source.isIndependentConfirmation && 'Independent confirmation']
        .filter(Boolean)
        .join(', ') || <span className="muted">None</span>,
  },
  {
    header: 'Page',
    className: 'col-wide',
    cell: (source) => <ExternalLink href={source.url}>{source.title?.trim() || undefined}</ExternalLink>,
  },
];

function NewsItem({ item }: { item: NewsDetail }) {
  return (
    <>
      <dl className="facts">
        <div>
          <dt>Published</dt>
          <dd>
            <Time value={item.publishedAt} empty="Unknown" />
          </dd>
        </div>
        <div>
          <dt>Discovered</dt>
          <dd>
            <Time value={item.discoveredAt} />
          </dd>
        </div>
      </dl>

      <section aria-labelledby="story-title">
        <h2 id="story-title">Original story</h2>
        <p className="prose">{item.description?.trim() || <span className="muted">No description.</span>}</p>
        <p>
          <ExternalLink href={item.originalUrl} />
        </p>
        {item.sources.length > 0 && (
          <DataTable
            caption="Story sources"
            columns={sourceColumns}
            rows={item.sources}
            rowKey={(source) => `${source.name} ${source.url}`}
          />
        )}
      </section>
    </>
  );
}

export function NewsDetailPage() {
  const { id = '' } = useParams();
  const query = useQuery(newsDetailQuery(id));
  return (
    <Page title={query.data?.title.trim() || 'News item'} before={<BackLink list="/news">News</BackLink>}>
      <QueryView query={query} singleRecord>{(item) => <NewsItem item={item} />}</QueryView>
    </Page>
  );
}

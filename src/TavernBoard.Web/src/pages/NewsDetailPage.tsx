import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { newsDetailQuery } from '../api/queries.ts';
import type { NewsDetail, NewsItemSource, Research } from '../api/types.ts';
import { BackLink } from '../components/BackLink.tsx';
import { DataTable, type Column } from '../components/DataTable.tsx';
import { ExternalLink } from '../components/ExternalLink.tsx';
import { Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { Status, StatusTag } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { enumLabel } from '../lib/format.ts';
import { jobColumns } from './jobColumns.tsx';

const itemJobColumns = jobColumns.filter((column) => column.header !== 'News item');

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

function ResearchReport({ research }: { research: Research }) {
  return (
    <>
      <dl className="facts">
        <div>
          <dt>Outcome</dt>
          <dd>
            <Status value={research.verificationStatus} />
          </dd>
        </div>
        <div>
          <dt>Confidence</dt>
          <dd>{research.confidenceScore} of 100</dd>
        </div>
        <div>
          <dt>Completed</dt>
          <dd>
            <Time value={research.completedAt} />
          </dd>
        </div>
      </dl>
      <p className="prose">{research.summary}</p>

      <h3>Claims</h3>
      {research.claims.length === 0 ? (
        <p className="muted">None.</p>
      ) : (
        <ol className="claims">
          {research.claims.map((claim, index) => (
            <li key={index}>
              <StatusTag tone={claim.isConfirmed ? 'ok' : 'warn'}>
                {claim.isConfirmed ? 'Confirmed' : 'Not confirmed'}
              </StatusTag>
              <p>{claim.statement}</p>
              {claim.supportingSourceUrls.length === 0 ? (
                <p className="muted">No supporting sources.</p>
              ) : (
                <ul className="links" aria-label="Supporting sources">
                  {claim.supportingSourceUrls.map((url, urlIndex) => (
                    <li key={urlIndex}>
                      <ExternalLink href={url} />
                    </li>
                  ))}
                </ul>
              )}
            </li>
          ))}
        </ol>
      )}

      <h3>Research sources</h3>
      {research.sources.length === 0 ? (
        <p className="muted">None.</p>
      ) : (
        <ul className="links">
          {research.sources.map((source, index) => (
            <li key={index}>
              <ExternalLink href={source.url}>{source.title.trim() || undefined}</ExternalLink>
            </li>
          ))}
        </ul>
      )}
    </>
  );
}

function NewsItem({ item }: { item: NewsDetail }) {
  return (
    <>
      <dl className="facts">
        <div>
          <dt>Stage</dt>
          <dd>
            <Status value={item.processingStatus} />
          </dd>
        </div>
        <div>
          <dt>Verification</dt>
          <dd>
            <Status value={item.verificationStatus} />
          </dd>
        </div>
        <div>
          <dt>Category</dt>
          <dd>{enumLabel(item.category)}</dd>
        </div>
        <div>
          <dt>Relevance</dt>
          <dd>{item.processingStatus === 'Discovered' ? 'Not scored' : `${item.relevanceScore} of 100`}</dd>
        </div>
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
        <div>
          <dt>Article</dt>
          <dd>
            {item.articleId ? (
              <Link to={`/articles/${item.articleId}`}>Read article</Link>
            ) : (
              <span className="muted">Not written</span>
            )}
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

      <section aria-labelledby="research-title">
        <h2 id="research-title">Research</h2>
        {item.research ? (
          <ResearchReport research={item.research} />
        ) : (
          <p className="muted">Not researched yet.</p>
        )}
      </section>

      <section aria-labelledby="jobs-title">
        <h2 id="jobs-title">Jobs</h2>
        {item.jobs.length === 0 ? (
          <p className="muted">No jobs yet.</p>
        ) : (
          <DataTable
            caption="Jobs for this story"
            columns={itemJobColumns}
            rows={item.jobs}
            rowKey={(job) => job.id}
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

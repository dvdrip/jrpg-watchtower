import { useQuery } from '@tanstack/react-query';
import { Link, useParams } from 'react-router';
import { articleDetailQuery } from '../api/queries.ts';
import type { ArticleDetail } from '../api/types.ts';
import { BackLink } from '../components/BackLink.tsx';
import { DataTable } from '../components/DataTable.tsx';
import { Markdown } from '../components/Markdown.tsx';
import { Page } from '../components/Page.tsx';
import { QueryView } from '../components/QueryView.tsx';
import { Status } from '../components/StatusTag.tsx';
import { Time } from '../components/Time.tsx';
import { publicationColumnsWithFullErrors } from './publicationColumns.tsx';

function Article({ article }: { article: ArticleDetail }) {
  return (
    <>
      {article.subtitle && <p className="lede">{article.subtitle}</p>}
      <dl className="facts">
        <div>
          <dt>Status</dt>
          <dd>
            <Status value={article.status} />
          </dd>
        </div>
        <div>
          <dt>Written</dt>
          <dd>
            <Time value={article.generatedAt} />
          </dd>
        </div>
        <div>
          <dt>Model</dt>
          <dd>{article.writingModel}</dd>
        </div>
        <div>
          <dt>Based on</dt>
          <dd>
            <Link to={`/news/${article.newsItemId}`}>News item</Link>
          </dd>
        </div>
      </dl>
      {article.status === 'Failed' && (
        <div className="notice notice-bad">
          <p>
            Check Substack first. If the post is not there, set <code>Articles.Status</code> to 1 in
            the database to try again. If it is there, set it to 3. See “Substack publishing” in the
            README.
          </p>
        </div>
      )}
      <section aria-labelledby="body-title">
        <h2 id="body-title">Article</h2>
        {article.bodyMarkdown.trim() ? (
          <Markdown source={article.bodyMarkdown} />
        ) : (
          <p className="muted">No text.</p>
        )}
      </section>
      <section aria-labelledby="publications-title">
        <h2 id="publications-title">Publication history</h2>
        {article.publications.length === 0 ? (
          <p className="muted">Not published yet.</p>
        ) : (
          <DataTable
            caption="Publication history"
            columns={publicationColumnsWithFullErrors}
            rows={article.publications}
            rowKey={(publication) => publication.id}
          />
        )}
      </section>
    </>
  );
}

export function ArticleDetailPage() {
  const { id = '' } = useParams();
  const query = useQuery(articleDetailQuery(id));
  return (
    <Page
      title={query.data?.title.trim() || 'Article'}
      before={<BackLink list="/articles">Articles</BackLink>}
    >
      <QueryView query={query} singleRecord>{(article) => <Article article={article} />}</QueryView>
    </Page>
  );
}

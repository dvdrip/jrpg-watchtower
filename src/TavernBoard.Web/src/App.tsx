import { Link, Route, Routes } from 'react-router';
import { Layout } from './components/Layout.tsx';
import { Page } from './components/Page.tsx';
import { ArticleDetailPage } from './pages/ArticleDetailPage.tsx';
import { ArticlesPage } from './pages/ArticlesPage.tsx';
import { ComingSoonPage } from './pages/ComingSoonPage.tsx';
import { AlreadyOutPage, JustReleasedPage } from './pages/ReleasedGamesPage.tsx';
import { JobsPage } from './pages/JobsPage.tsx';
import { NewsDetailPage } from './pages/NewsDetailPage.tsx';
import { NewsPage } from './pages/NewsPage.tsx';
import { OverviewPage } from './pages/OverviewPage.tsx';
import { PublicationsPage } from './pages/PublicationsPage.tsx';
import { SourcesPage } from './pages/SourcesPage.tsx';
import { WatchlistPage } from './pages/WatchlistPage.tsx';

function NotFoundPage() {
  return (
    <Page title="Page not found">
      <p>
        <Link to="/">Go to the overview</Link>
      </p>
    </Page>
  );
}

export function App() {
  return (
    <Routes>
      <Route element={<Layout />}>
        <Route index element={<OverviewPage />} />
        <Route path="coming-soon" element={<ComingSoonPage />} />
        <Route path="just-released" element={<JustReleasedPage />} />
        <Route path="already-out" element={<AlreadyOutPage />} />
        <Route path="watchlist" element={<WatchlistPage />} />
        <Route path="sources" element={<SourcesPage />} />
        <Route path="news" element={<NewsPage />} />
        <Route path="news/:id" element={<NewsDetailPage />} />
        <Route path="articles" element={<ArticlesPage />} />
        <Route path="articles/:id" element={<ArticleDetailPage />} />
        <Route path="publications" element={<PublicationsPage />} />
        <Route path="jobs" element={<JobsPage />} />
        <Route path="*" element={<NotFoundPage />} />
      </Route>
    </Routes>
  );
}

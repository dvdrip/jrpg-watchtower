import { useEffect, useRef, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router';
import { focusPageTitle } from '../lib/focus.ts';
import { ErrorBoundary } from './ErrorBoundary.tsx';

const NAV = [
  { to: '/', label: 'Overview' },
  { to: '/coming-soon', label: 'Coming soon' },
  { to: '/watchlist', label: 'Watchlist' },
  { to: '/sources', label: 'Sources' },
  { to: '/news', label: 'News' },
  { to: '/articles', label: 'Articles' },
  { to: '/publications', label: 'Publications' },
  { to: '/jobs', label: 'Jobs' },
];

function BoardMark() {
  return (
    <svg className="board-mark" viewBox="0 0 48 40" aria-hidden="true">
      <path className="frame" d="M24 0 46 8v3H2V8zM6 11h3v29H6zM39 11h3v29h-3zM4 13h40v20H4z" />
      <path className="note" d="M8 16h9v11H8zM31 16h9v8h-9z" />
      <path className="quest" d="M19.5 16h9v14h-9z" />
    </svg>
  );
}

export function Layout() {
  const { pathname } = useLocation();
  // Storing the path closes the menu on navigation.
  const [menuPath, setMenuPath] = useState<string | null>(null);
  const menuOpen = menuPath === pathname;

  const previousPath = useRef(pathname);
  useEffect(() => {
    if (previousPath.current === pathname) return;
    previousPath.current = pathname;
    window.scrollTo(0, 0);
    focusPageTitle({ preventScroll: true });
  }, [pathname]);

  return (
    <div className="shell">
      <a className="skip-link" href="#main">
        Skip to content
      </a>
      <header className="rail">
        <div className="brand">
          <BoardMark />
          <span>
            Tavern <b>Board</b>
          </span>
        </div>
        <button
          type="button"
          className="menu-button"
          aria-expanded={menuOpen}
          aria-controls="main-nav"
          onClick={() => setMenuPath(menuOpen ? null : pathname)}
        >
          Menu
        </button>
        <nav id="main-nav" aria-label="Main" className={menuOpen ? 'open' : undefined}>
          <ul>
            {NAV.map(({ to, label }) => (
              <li key={to}>
                <NavLink to={to} end={to === '/'} onClick={() => setMenuPath(null)}>
                  {label}
                </NavLink>
              </li>
            ))}
          </ul>
        </nav>
      </header>
      <main id="main" tabIndex={-1}>
        <ErrorBoundary key={pathname}>
          <Outlet />
        </ErrorBoundary>
      </main>
    </div>
  );
}

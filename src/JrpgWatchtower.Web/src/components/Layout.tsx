import { useEffect, useRef, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router';
import { focusPageTitle } from '../lib/focus.ts';
import { ErrorBoundary } from './ErrorBoundary.tsx';

const NAV = [
  { to: '/', label: 'Overview' },
  { to: '/watchlist', label: 'Watchlist' },
  { to: '/sources', label: 'Sources' },
  { to: '/news', label: 'News' },
  { to: '/articles', label: 'Articles' },
  { to: '/publications', label: 'Publications' },
  { to: '/jobs', label: 'Jobs' },
];

function TowerMark() {
  return (
    <svg className="tower-mark" viewBox="0 0 64 40" aria-hidden="true">
      <path className="beam" d="M16 12 64 0v26z" />
      <path className="tower" d="M8 8h16l-3-6H11zM10 10h12v7H10zM6 18h20v3H6zM10 23h12l3 17H7z" />
      <path className="lamp" d="M13 11.5h6v4h-6z" />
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
          <TowerMark />
          <span>
            JRPG <b>Watchtower</b>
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

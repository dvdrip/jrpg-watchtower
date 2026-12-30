import { useEffect, useRef, useState } from 'react';
import { NavLink, Outlet, useLocation } from 'react-router';
import { focusPageTitle } from '../lib/focus.ts';
import { ErrorBoundary } from './ErrorBoundary.tsx';

const NAV = [
  { to: '/', label: 'Overview' },
  { to: '/coming-soon', label: 'Coming soon' },
  { to: '/just-released', label: 'Just released' },
  { to: '/already-out', label: 'Already out' },
  { to: '/watchlist', label: 'Watchlist' },
  { to: '/sources', label: 'Sources' },
  { to: '/news', label: 'News' },
  { to: '/articles', label: 'Articles' },
  { to: '/publications', label: 'Publications' },
  { to: '/jobs', label: 'Jobs' },
];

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
          Tavern <b>Board</b>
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

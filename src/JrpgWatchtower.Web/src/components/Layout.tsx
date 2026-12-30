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

function Lantern({ x }: { x: number }) {
  return (
    <g transform={`translate(${x} 0)`}>
      <path stroke="#8b8478" strokeWidth="2" d="M0 7v17" />
      <path fill="#b5321f" stroke="#5a130b" strokeWidth="1.5" d="M-7 28h14c6 7 6 17 0 24H-7c-6-7-6-17 0-24z" />
      <path fill="#f3c96a" d="M-4 31h8c3 5 3 13 0 18h-8c-3-5-3-13 0-18z" />
      <path fill="none" stroke="#8c2416" strokeWidth="1" d="M-10 34h20M-11 40h22M-10 46h20" />
      <path fill="#3b2412" d="M-6 24H6v4H-6zM-6 52H6v3H-6z" />
      <path stroke="#dda63f" strokeWidth="2" d="M0 55v10" />
    </g>
  );
}

function BoardMark() {
  return (
    <svg className="board-mark" viewBox="-28 0 152 104" aria-hidden="true">
      <path fill="none" stroke="#8b8478" strokeWidth="4" strokeLinecap="round" d="M-24 6h144" />
      <path fill="none" stroke="#8b8478" strokeWidth="2.5" d="M22 7v23M74 7v23" />
      <path fill="#2f5c34" stroke="#14261a" strokeWidth="3" strokeLinejoin="round" d="M14 30h68v36c0 16-16 26-34 34C30 92 14 82 14 66z"/>
      <path fill="none" stroke="#234827" strokeWidth="2" d="M31 32v55M48 32v64M65 32v55"/>
      <path fill="none" stroke="#dda63f" strokeWidth="3" strokeLinejoin="round" d="M19 35h58v30c0 13-13 21-29 28-16-7-29-15-29-28z"/>
      <path fill="#f0e2bf" stroke="#7a6136" strokeWidth="1.5" strokeLinejoin="round" d="m31 43 35-2 1 35-6 5-29 1z"/>
      <path stroke="#7a6136" strokeWidth="2" d="M37 66h12M37 72h9"/>
      <path fill="#97271b" d="M54 67h9v9h-9z"/>
      <path stroke="#f0e2bf" strokeWidth="1.5" d="M56 70h5M58.500 70v4"/>
      <path fill="#dfe3e2" stroke="#3b4245" strokeWidth="1.5" strokeLinejoin="round" d="M45.500 36h6v21l-3 7-3-7z"/>
      <path fill="#dda63f" stroke="#5a3c0c" strokeWidth="1.500" strokeLinejoin="round" d="M37 32h23v5H37z"/>
      <path fill="#97271b" stroke="#4d120b" strokeWidth="1.500" d="M45.500 18h6v14h-6z"/>
      <circle cx="48.500" cy="16" r="4" fill="#dda63f" stroke="#5a3c0c" strokeWidth="1.500"/>
      <Lantern x={-12} />
      <Lantern x={108} />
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

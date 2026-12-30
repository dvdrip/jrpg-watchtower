import { Link, useLocation } from 'react-router';

export function BackLink({ list, children }: { list: string; children: string }) {
  const state: unknown = useLocation().state;
  const from =
    typeof state === 'object' && state !== null && 'from' in state && typeof state.from === 'string'
      ? state.from
      : '';
  return (
    <p className="back">
      <Link to={from.startsWith(`${list}?`) ? from : list}>
        <span aria-hidden="true">← </span>
        {children}
      </Link>
    </p>
  );
}

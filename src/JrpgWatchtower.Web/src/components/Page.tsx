import type { ReactNode } from 'react';

interface PageProps {
  title: string;
  before?: ReactNode;
  actions?: ReactNode;
  children: ReactNode;
}

export function Page({ title, before, actions, children }: PageProps) {
  return (
    <>
      <title>{`${title} · JRPG Watchtower`}</title>
      {before}
      <header className="page-header">
        <h1 id="page-title" tabIndex={-1}>
          {title}
        </h1>
        {actions}
      </header>
      {children}
    </>
  );
}

export function EmptyState({ title, children }: { title: string; children?: ReactNode }) {
  return (
    <div className="state">
      <h2>{title}</h2>
      {children}
    </div>
  );
}

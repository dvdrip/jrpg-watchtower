import type { ReactNode } from 'react';

export type Tone = 'ok' | 'wait' | 'warn' | 'bad' | 'off';

const SHAPES: Record<Tone, ReactNode> = {
  ok: (
    <>
      <circle cx="8" cy="8" r="7" fill="currentColor" />
      <path d="m4.8 8.2 2.2 2.2 4.2-4.6" fill="none" stroke="var(--panel)" strokeWidth="1.8" />
    </>
  ),
  wait: <circle cx="8" cy="8" r="6" fill="none" stroke="currentColor" strokeWidth="1.8" />,
  warn: (
    <>
      <path d="M8 .8 15.2 8 8 15.2.8 8z" fill="currentColor" />
      <path d="M8 4.5v4M8 10v1.6" stroke="var(--panel)" strokeWidth="1.7" />
    </>
  ),
  bad: (
    <>
      <path d="M8 1 15.6 14.6H.4z" fill="currentColor" />
      <path d="M8 5.6v4.2M8 11.2v1.6" stroke="var(--panel)" strokeWidth="1.7" />
    </>
  ),
  off: <path d="M2.5 8h11" stroke="currentColor" strokeWidth="2.4" />,
};

export function StatusTag({ tone, children }: { tone: Tone; children: ReactNode }) {
  return (
    <span className={`status status-${tone}`}>
      <svg viewBox="0 0 16 16" aria-hidden="true">
        {SHAPES[tone]}
      </svg>
      {children}
    </span>
  );
}

export function ActiveStatus({ active }: { active: boolean }) {
  return <StatusTag tone={active ? 'ok' : 'off'}>{active ? 'Active' : 'Inactive'}</StatusTag>;
}

import type { ReactNode } from 'react';
import { enumLabel } from '../lib/format.ts';

export type Tone = 'ok' | 'busy' | 'wait' | 'warn' | 'bad' | 'off';

const TONES: Record<string, Tone> = {
  Discovered: 'wait',
  Pending: 'wait',
  Draft: 'wait',
  Classified: 'busy',
  Researching: 'busy',
  ResearchComplete: 'busy',
  EditorialEvaluation: 'busy',
  ReadyToWrite: 'busy',
  ArticleGenerated: 'busy',
  InResearch: 'busy',
  Publishing: 'busy',
  Running: 'busy',
  Approved: 'ok',
  Published: 'ok',
  Verified: 'ok',
  Succeeded: 'ok',
  Contradictory: 'warn',
  Failed: 'bad',
  Rejected: 'off',
  Ignored: 'off',
  Cancelled: 'off',
};

const SHAPES: Record<Tone, ReactNode> = {
  ok: (
    <>
      <circle cx="8" cy="8" r="7" fill="currentColor" />
      <path d="m4.8 8.2 2.2 2.2 4.2-4.6" fill="none" stroke="var(--panel)" strokeWidth="1.8" />
    </>
  ),
  busy: (
    <>
      <circle cx="8" cy="8" r="6" fill="none" stroke="currentColor" strokeWidth="1.8" />
      <path d="M8 2a6 6 0 0 1 0 12z" fill="currentColor" />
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

export function Status({ value }: { value: string }) {
  return <StatusTag tone={TONES[value] ?? 'wait'}>{enumLabel(value)}</StatusTag>;
}

export function ActiveStatus({ active }: { active: boolean }) {
  return <StatusTag tone={active ? 'ok' : 'off'}>{active ? 'Active' : 'Inactive'}</StatusTag>;
}

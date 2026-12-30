import type { NewsSource } from '../api/types.ts';

// The worker checks RSS sources every 30 minutes, so this is three missed runs.
const LATE_CHECK_MS = 90 * 60_000;

export const isCheckedSource = (source: NewsSource) => source.isActive && source.sourceType === 'Rss';

export function isLate(source: NewsSource, now: number): boolean {
  if (!isCheckedSource(source)) return false;
  const age = now - Date.parse(source.lastCheckedAt ?? source.createdAt);
  return !(age <= LATE_CHECK_MS);
}

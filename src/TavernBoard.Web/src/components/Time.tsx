import { formatDateTime, formatRelative } from '../lib/format.ts';
import { useNow } from '../lib/useNow.ts';

export function Time({ value, empty = 'Not yet' }: { value: string | null; empty?: string }) {
  const now = useNow();
  if (value === null) return <span className="muted">{empty}</span>;
  const date = new Date(value);
  if (Number.isNaN(date.getTime())) return <span className="muted">Unknown date</span>;
  return (
    <time dateTime={value} className="time">
      {formatDateTime(date)} <span className="muted">{formatRelative(date, now)}</span>
    </time>
  );
}

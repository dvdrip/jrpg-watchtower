import type { ReleasePrecision } from '../api/types.ts';

export function formatRelease(date: string | null, precision: ReleasePrecision): string {
  const [year, month, day] = (date ?? '').split('-').map(Number);
  if (!year || !month || !day) return 'No date yet';
  const show = (options: Intl.DateTimeFormatOptions) =>
    new Intl.DateTimeFormat('en-US', { ...options, timeZone: 'UTC' }).format(Date.UTC(year, month - 1, day));
  switch (precision) {
    case 'Day':
      return show({ dateStyle: 'medium' });
    case 'Month':
      return show({ month: 'long', year: 'numeric' });
    case 'Quarter':
      return `Q${Math.ceil(month / 3)} ${year}`;
    case 'Year':
      return String(year);
    case 'Unknown':
      return 'No date yet';
  }
}

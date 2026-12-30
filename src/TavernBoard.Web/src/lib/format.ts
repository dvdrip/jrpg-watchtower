const SPECIAL_LABELS: Record<string, string> = {
  DLC: 'DLC',
  Rss: 'RSS',
};

export function enumLabel(value: string): string {
  const special = SPECIAL_LABELS[value];
  if (special) return special;
  const words = value.replace(/([a-z])([A-Z])/g, '$1 $2').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

export function formatNumber(value: number): string {
  return new Intl.NumberFormat().format(value);
}

export function formatDateTime(date: Date): string {
  return new Intl.DateTimeFormat(undefined, { dateStyle: 'medium', timeStyle: 'short' }).format(date);
}

const UNITS: [Intl.RelativeTimeFormatUnit, number][] = [
  ['day', 86_400_000],
  ['hour', 3_600_000],
  ['minute', 60_000],
];

export function formatRelative(date: Date, now: number): string {
  const difference = date.getTime() - now;
  for (const [unit, size] of UNITS) {
    if (Math.abs(difference) >= size) {
      return new Intl.RelativeTimeFormat('en', { numeric: 'auto' }).format(
        Math.trunc(difference / size),
        unit,
      );
    }
  }
  return 'just now';
}

export function plural(count: number, singular: string, pluralForm = `${singular}s`): string {
  return `${formatNumber(count)} ${count === 1 ? singular : pluralForm}`;
}

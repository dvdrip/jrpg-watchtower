import { describe, expect, it } from 'vitest';
import { ApiError } from '../api/client.ts';
import { enumLabel, formatRelative } from './format.ts';
import { parseLines, toFormErrors } from './formErrors.ts';
import { formatRelease } from './release.ts';
import { safeHttpUrl } from './safeUrl.ts';
import { parsePage } from './useListParams.ts';

describe('safeHttpUrl', () => {
  it.each(['https://example.com/a?b=c', 'http://localhost:8080'])('accepts %s', (value) => {
    expect(safeHttpUrl(value)).not.toBeNull();
  });

  it.each([
    'javascript:alert(1)',
    ' JaVaScRiPt:alert(1)',
    'java\nscript:alert(1)',
    'data:text/html,<script>alert(1)</script>',
    'vbscript:x',
    'file:///c:/windows',
    'ftp://example.com',
    '//example.com',
    '/watchlist',
    'https://trusted.com@evil.com',
    'not a url',
    '',
    null,
  ])('rejects %s', (value) => {
    expect(safeHttpUrl(value)).toBeNull();
  });
});

describe('toFormErrors', () => {
  it('matches server keys to fields and keeps the rest', () => {
    const error = new ApiError('http', 'Invalid', {
      errors: { 'Aliases[1]': ['Too long'], '$.name': ['Required'], Other: ['Odd'] },
    });
    expect(toFormErrors(error, ['name', 'aliases'])).toEqual({
      fields: { aliases: 'Too long', name: 'Required' },
      form: ['Odd'],
    });
  });
});

describe('formatting', () => {
  it('labels enum values', () => {
    expect(enumLabel('EditorialEvaluation')).toBe('Editorial evaluation');
    expect(enumLabel('DLC')).toBe('DLC');
    expect(enumLabel('Rss')).toBe('RSS');
  });

  it('describes time relative to now', () => {
    const now = Date.parse('2026-01-02T12:00:00Z');
    expect(formatRelative(new Date('2026-01-02T10:10:00Z'), now)).toBe('1 hour ago');
    expect(formatRelative(new Date('2026-01-02T11:59:50Z'), now)).toBe('just now');
  });
});

it.each([
  ['2027-02-04', 'Day', 'Feb 4, 2027'],
  ['2027-08-31', 'Month', 'August 2027'],
  ['2027-03-31', 'Quarter', 'Q1 2027'],
  ['2027-12-31', 'Year', '2027'],
  [null, 'Unknown', 'No date yet'],
] as const)('shows release %s (%s) as %s', (date, precision, expected) => {
  expect(formatRelease(date, precision)).toBe(expected);
});

it('splits lines, trims them and drops repeats', () => {
  expect(parseLines(' Ys \r\n\nys\nTrails')).toEqual(['Ys', 'Trails']);
});

it.each([
  ['3', 3],
  ['0', 1],
  ['-2', 1],
  ['1.5', 1],
  ['99999999999', 1],
  [null, 1],
])('parses page %s as %i', (value, expected) => {
  expect(parsePage(value)).toBe(expected);
});

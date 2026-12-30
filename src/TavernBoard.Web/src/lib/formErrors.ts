import { ApiError } from '../api/client.ts';

export type FieldErrors<F extends string> = Partial<Record<F, string>>;

export interface FormErrors<F extends string> {
  fields: FieldErrors<F>;
  form: string[];
}

// "$.Aliases[2]" -> "aliases"
function fieldName(key: string): string {
  const name = key.replace(/^\$\.?/, '').split(/[.[]/)[0] ?? '';
  return name.charAt(0).toLowerCase() + name.slice(1);
}

export function toFormErrors<F extends string>(error: unknown, fields: readonly F[]): FormErrors<F> {
  if (!(error instanceof ApiError)) {
    return { fields: {}, form: ['Could not save. Try again.'] };
  }
  if (error.kind === 'unreachable') {
    return {
      fields: {},
      form: ['API not reachable. The change may not be saved.'],
    };
  }

  const result: FormErrors<F> = { fields: {}, form: [] };
  for (const [key, messages] of Object.entries(error.errors)) {
    const field = fields.find((candidate) => candidate === fieldName(key));
    const message = messages.join(' ');
    if (field) {
      const existing = result.fields[field];
      result.fields[field] = existing ? `${existing} ${message}` : message;
    } else {
      result.form.push(message);
    }
  }
  if (Object.keys(error.errors).length === 0) {
    result.form.push(error.detail ? `${error.message}: ${error.detail}` : error.message);
  }
  return result;
}

export const MAX_TEXT_LENGTH = 200;

export function parseLines(value: string): string[] {
  const seen = new Set<string>();
  return value
    .split(/\r?\n/)
    .map((line) => line.trim())
    .filter((line) => {
      const key = line.toLowerCase();
      if (!line || seen.has(key)) return false;
      seen.add(key);
      return true;
    });
}

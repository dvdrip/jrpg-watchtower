import { useSearchParams } from 'react-router';

type FilterOptions = Record<string, readonly string[]>;
type FilterValues<F extends FilterOptions> = { [K in keyof F]?: F[K][number] };

export function parsePage(value: string | null): number {
  if (!value || !/^\d{1,7}$/.test(value)) return 1;
  return Math.max(1, Number(value));
}

// Unknown values are ignored because the API would answer them with a 400.
export function useListParams<const F extends FilterOptions>(options: F) {
  const [params, setParams] = useSearchParams();

  const filters: FilterValues<F> = {};
  for (const key of Object.keys(options) as (keyof F & string)[]) {
    const value = params.get(key);
    if (value !== null && options[key]?.includes(value)) filters[key] = value;
  }

  function setFilters(changes: Record<string, string>) {
    setParams((current) => {
      const next = new URLSearchParams(current);
      next.delete('page');
      for (const [key, value] of Object.entries(changes)) {
        if (value) next.set(key, value);
        else next.delete(key);
      }
      return next;
    });
  }

  return {
    filters,
    search: (params.get('search') ?? '').trim(),
    page: parsePage(params.get('page')),
    setFilters,
  };
}

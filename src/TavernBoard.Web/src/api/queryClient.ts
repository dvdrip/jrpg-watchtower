import { QueryClient } from '@tanstack/react-query';
import { ApiError } from './client.ts';

export function createQueryClient(): QueryClient {
  return new QueryClient({
    defaultOptions: {
      queries: {
        // The API is local, so it works while the browser is offline.
        networkMode: 'always',
        staleTime: 15_000,
        retry: (count, error) => count < 1 && error instanceof ApiError && error.kind === 'unreachable',
        retryDelay: 400,
      },
      mutations: { networkMode: 'always', retry: false },
    },
  });
}

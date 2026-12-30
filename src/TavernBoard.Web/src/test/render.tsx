import { QueryClientProvider } from '@tanstack/react-query';
import { render } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, useLocation } from 'react-router';
import { createQueryClient } from '../api/queryClient.ts';
import { App } from '../App.tsx';

export function renderApp(path: string) {
  let url = '';
  function UrlProbe() {
    const { pathname, search } = useLocation();
    url = pathname + search;
    return null;
  }
  const client = createQueryClient();
  client.setDefaultOptions({ queries: { ...client.getDefaultOptions().queries, retry: false } });
  render(
    <QueryClientProvider client={client}>
      <MemoryRouter initialEntries={[path]}>
        <App />
        <UrlProbe />
      </MemoryRouter>
    </QueryClientProvider>,
  );
  return { user: userEvent.setup(), url: () => url };
}

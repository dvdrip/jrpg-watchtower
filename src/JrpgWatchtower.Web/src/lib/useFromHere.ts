import { useLocation } from 'react-router';

// Link state that lets BackLink return to the list with its filters.
export function useFromHere() {
  const { pathname, search } = useLocation();
  return { from: pathname + search };
}

import { useState } from 'react';
import { useLocation } from 'react-router';

// Every navigation resets the draft, so the box never disagrees with the URL.
export function useSearchDraft(applied: string) {
  const { key } = useLocation();
  const [draft, setDraft] = useState(applied);
  const [seenKey, setSeenKey] = useState(key);
  if (seenKey !== key) {
    setSeenKey(key);
    setDraft(applied);
  }
  return [draft, setDraft] as const;
}

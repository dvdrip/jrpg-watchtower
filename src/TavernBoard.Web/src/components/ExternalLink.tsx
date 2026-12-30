import type { ReactNode } from 'react';
import { safeHttpUrl } from '../lib/safeUrl.ts';

interface ExternalLinkProps {
  href: string | null | undefined;
  children?: ReactNode;
}

export function ExternalLink({ href, children }: ExternalLinkProps) {
  const url = safeHttpUrl(href);
  if (!url) {
    return (
      <span>
        {children ? <>{children} </> : null}
        <span className="muted">{href ? `${href} (unsupported address)` : '(no address)'}</span>
      </span>
    );
  }
  // The text can be written by anyone, so the real host is always visible.
  return (
    <span>
      <a href={url.href} target="_blank" rel="noopener noreferrer">
        {children ?? url.href}
        <span className="visually-hidden"> (opens in a new tab)</span>
      </a>
      {children && children !== url.host ? <span className="host"> {url.host}</span> : null}
    </span>
  );
}

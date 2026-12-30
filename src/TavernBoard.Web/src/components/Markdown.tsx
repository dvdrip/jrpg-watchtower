import { Fragment, type ReactNode } from 'react';
import { ExternalLink } from './ExternalLink.tsx';

// Covers what the article writer uses. Anything else stays visible as plain text, HTML included.
const INLINE =
  /\[([^[\]]+)\]\((?:<([^<>]+)>|([^()\s<>]+(?:\([^()\s]*\)[^()\s]*)*))(?:\s+"[^"]*")?\)|\*\*(\S(?:.{0,500}?\S)?)\*\*|(?<![\w*])\*([^\s*](?:[^*]*[^\s*])?)\*(?![\w*])|(?<!\w)_([^\s_](?:[^_]*[^\s_])?)_(?!\w)/g;
const HEADING = /^#{1,6}\s+(?=\S)/;
const BULLET = /^\s*[-*+]\s+/;
const NUMBER = /^\s*(\d{1,9})[.)]\s+/;

function inline(text: string): ReactNode {
  const parts: ReactNode[] = [];
  let end = 0;
  for (const match of text.matchAll(INLINE)) {
    const [all, label, wrapped, plain, bold, star, underscore] = match;
    const href = wrapped ?? plain;
    const italic = star ?? underscore;
    parts.push(text.slice(end, match.index));
    if (href) parts.push(<ExternalLink href={href}>{label}</ExternalLink>);
    else if (bold) parts.push(<strong>{inline(bold)}</strong>);
    else if (italic) parts.push(<em>{inline(italic)}</em>);
    end = match.index + all.length;
  }
  parts.push(text.slice(end));
  return parts.map((part, index) => <Fragment key={index}>{part}</Fragment>);
}

function headingText(line: string): string {
  const text = line.replace(HEADING, '').trimEnd();
  // "Combat ##" is closed by the marks, but "C#" keeps its own.
  const unmarked = text.replace(/#{1,6}$/, '');
  return /\s$/.test(unmarked) ? unmarked.trimEnd() : text;
}

type Kind = 'heading' | 'bullets' | 'numbers' | 'text';

function kindOf(line: string): Kind {
  if (HEADING.test(line)) return 'heading';
  if (BULLET.test(line)) return 'bullets';
  return NUMBER.test(line) ? 'numbers' : 'text';
}

function toBlocks(source: string): { kind: Kind; lines: string[] }[] {
  const blocks: { kind: Kind; lines: string[] }[] = [];
  let open = false;
  for (const line of source.split(/\r?\n/)) {
    if (!line.trim()) {
      open = false;
      continue;
    }
    const kind = kindOf(line);
    const last = blocks.at(-1);
    if (open && last && kind !== 'heading' && last.kind === kind) {
      last.lines.push(line);
    } else if (open && last && kind === 'text' && last.kind !== 'heading') {
      // A long list item can continue on the next line.
      last.lines.push(`${last.lines.pop() ?? ''} ${line.trim()}`);
    } else {
      blocks.push({ kind, lines: [line] });
    }
    open = true;
  }
  return blocks;
}

export function Markdown({ source }: { source: string }) {
  return (
    <div className="markdown">
      {toBlocks(source).map(({ kind, lines }, index) => {
        if (kind === 'heading') return <h3 key={index}>{inline(headingText(lines[0] ?? ''))}</h3>;
        if (kind === 'text') return <p key={index}>{inline(lines.map((line) => line.trim()).join(' '))}</p>;
        const items = lines.map((line, item) => (
          <li key={item}>{inline(line.replace(kind === 'bullets' ? BULLET : NUMBER, ''))}</li>
        ));
        if (kind === 'bullets') return <ul key={index}>{items}</ul>;
        return (
          <ol key={index} start={Number(NUMBER.exec(lines[0] ?? '')?.[1])}>
            {items}
          </ol>
        );
      })}
    </div>
  );
}

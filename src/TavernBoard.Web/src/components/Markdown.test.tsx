import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { Markdown } from './Markdown.tsx';

const show = (source: string) => render(<Markdown source={source} />).container;

describe('Markdown', () => {
  it('shows paragraphs, headings and lists', () => {
    const page = show('## Combat\nTurn-based,\nwith a grid.\n\n- Six members\n- One\n  castle\n\n1. First\n2. Second');
    expect(screen.getByRole('heading', { level: 3, name: 'Combat' })).toBeInTheDocument();
    expect(page.querySelector('p')).toHaveTextContent('Turn-based, with a grid.');
    expect([...page.querySelectorAll('ul li')].map((item) => item.textContent)).toEqual(['Six members', 'One castle']);
    expect(page.querySelectorAll('ol li')).toHaveLength(2);
  });

  it('shows the source as a link, with its site once', () => {
    const page = show('Source: [example.com](https://example.com/news/1)');
    expect(screen.getByRole('link', { name: /^example\.com/ })).toHaveAttribute('href', 'https://example.com/news/1');
    expect(page.textContent.match(/example\.com/g)).toHaveLength(1);
  });

  it('shows the real site when a link says something else', () => {
    expect(show('[Steam](https://example.com/a)')).toHaveTextContent('example.com');
  });

  it('shows bold and italic text', () => {
    const page = show('**Bold** and *slanted* or _this_, but 2 * 3 * 4 and snake_case_name stay');
    expect(page.querySelector('strong')).toHaveTextContent('Bold');
    expect([...page.querySelectorAll('em')].map((text) => text.textContent)).toEqual(['slanted', 'this']);
    expect(page).toHaveTextContent('2 * 3 * 4 and snake_case_name stay');
  });

  it('keeps HTML and unsafe links as text', () => {
    const page = show('<img src=x onerror="alert(1)"> [link](javascript:alert)\n\n<script>alert(1)</script>');
    expect(page).toHaveTextContent('<img src=x onerror="alert(1)">');
    expect(page.querySelector('img, script, a')).toBeNull();
  });
});

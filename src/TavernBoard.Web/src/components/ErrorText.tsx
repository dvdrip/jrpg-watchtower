export function ErrorText({ text, full = false }: { text: string | null; full?: boolean }) {
  if (!text) return <span className="muted">None</span>;
  if (full || text.length <= 240) return <p className="error-text">{text}</p>;
  return (
    <details className="error-text">
      <summary>{text.slice(0, 160)}…</summary>
      <p>{text}</p>
    </details>
  );
}

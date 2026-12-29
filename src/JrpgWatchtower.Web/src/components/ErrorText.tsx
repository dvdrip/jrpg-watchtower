export function ErrorText({ text }: { text: string | null }) {
  if (!text) return <span className="muted">None</span>;
  if (text.length <= 240) return <p className="error-text">{text}</p>;
  return (
    <details className="error-text">
      <summary>{text.slice(0, 160)}…</summary>
      <p>{text}</p>
    </details>
  );
}

export function safeHttpUrl(value: string | null | undefined): URL | null {
  if (!value) return null;
  let url: URL;
  try {
    url = new URL(value);
  } catch {
    return null;
  }
  if (url.protocol !== 'http:' && url.protocol !== 'https:') return null;
  // https://trusted.com@evil.com goes to evil.com
  if (url.username || url.password) return null;
  return url;
}

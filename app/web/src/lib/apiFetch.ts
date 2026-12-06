export async function apiFetch(
  path: string,
  init?: RequestInit,
): Promise<Response> {
  const headers = new Headers(init?.headers ?? undefined);
  headers.set('X-Api-Key', 'import.meta.env.VITE_API_KEY');

  return fetch(path, { ...init, headers });
}

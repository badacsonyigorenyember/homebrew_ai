import createClient from 'openapi-fetch';
import type { paths } from '@/lib/apiSchema';

export const apiClient = createClient<paths>({
  baseUrl: 'window.location.origin',
  headers: { 'X-Api-Key': import.meta.env.VITE_API_KEY },
});

export function dataOrThrow<T>(
  result: { data?: T; response: Response },
  failure: string,
): T {
  if (result.data === undefined) {
    throw new Error(`${failure}: ${result.response.status}`);
  } else {
    return result.data;
  }
}

import { setupServer } from 'msw/node';
import { http, HttpResponse } from 'msw/http';
import type { HealthResponse } from '@/features/health/useHealth';

export const server = setupServer(
  http.get<never, never, HealthResponse>('/api/health', () =>
    HttpResponse.json({ database: 'ok', status: 'ok' }),
  ),
  http.get('/api/batches', () => HttpResponse.json([])),
);

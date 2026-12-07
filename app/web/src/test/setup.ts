import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach, afterAll } from 'vitest';
import { server } from './server';

server.listen({ onUnhandledFrame: 'error' });

afterEach(() => cleanup());
afterEach(() => server.resetHandlers());
afterAll(() => server.close());

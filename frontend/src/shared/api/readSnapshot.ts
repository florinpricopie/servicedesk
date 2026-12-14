import type { z } from 'zod';
import { HttpError } from './errors';
import { request } from './http';

// Only realtime catch-up reads opt in. Keep retries inside the original
// snapshot so live updates are replayed across the whole recovery window.
const delays = [500, 1500];
const transient = new Set([408, 500, 502, 503, 504]);

function wait(ms: number, signal: AbortSignal) {
  return new Promise<void>(resolve => {
    const finish = () => {
      clearTimeout(timer);
      signal.removeEventListener('abort', finish);
      resolve();
    };
    const timer = setTimeout(finish, ms);
    signal.addEventListener('abort', finish, { once: true });
    if (signal.aborted) finish();
  });
}

export async function readSnapshot<T>(
  path: string, schema: z.ZodType<T>, token: string, recovery?: AbortSignal, isLatest = () => true,
): Promise<T> {
  for (let attempt = 0; ; attempt++) {
    recovery?.throwIfAborted();
    try {
      const result = await request(path, schema, { token, signal: recovery });
      recovery?.throwIfAborted();
      return result;
    } catch (error) {
      // Fetch rejects with TypeError on network failures. Invalid JSON and DTOs
      // are reported as application errors by the HTTP client.
      const retryable = error instanceof TypeError || (error instanceof HttpError && transient.has(error.status));
      if (!recovery || recovery.aborted || !retryable || attempt >= delays.length || !isLatest()) throw error;
      await wait(delays[attempt], recovery);
      if (!isLatest()) throw error;
    }
  }
}

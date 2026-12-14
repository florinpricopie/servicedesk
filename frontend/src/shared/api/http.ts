import type { z } from 'zod';
import { responseError } from './errors';

type RequestOptions = { method?: string; body?: unknown; token?: string; signal?: AbortSignal };

export async function request<T>(path: string, schema: z.ZodType<T>, options: RequestOptions = {}): Promise<T> {
  const response = await fetch(path, {
    method: options.method ?? 'GET',
    signal: options.signal,
    headers: { ...(options.body !== undefined ? { 'Content-Type': 'application/json' } : {}), ...(options.token ? { Authorization: `Bearer ${options.token}` } : {}) },
    body: options.body !== undefined ? JSON.stringify(options.body) : undefined,
  });
  if (!response.ok) throw await responseError(response);

  const invalidResponse = 'The server returned an invalid response.';
  let payload: unknown;
  if (response.status !== 204) {
    try {
      payload = await response.json();
    } catch (error) {
      if (error instanceof SyntaxError) throw new Error(invalidResponse);
      throw error;
    }
  }

  const result = schema.safeParse(payload);
  if (!result.success) {
    // Only explicit application messages should reach the UI.
    const issue = result.error.issues[0];
    throw new Error(issue?.code === 'custom' ? issue.message : invalidResponse);
  }
  return result.data;
}

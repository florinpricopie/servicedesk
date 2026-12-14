import { QueryClient, QueryClientProvider } from '@tanstack/react-query';
import { cleanup, renderHook, waitFor } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { useBillingStatus } from '../../../src/features/billing';
import { gate } from '../../support/async';

afterEach(cleanup);

test('the previous balance stays hidden while the next session loads', async () => {
  const next = gate();
  const http = vi.fn()
    .mockResolvedValueOnce(Response.json({ enabled: true, credits: 3 }))
    .mockImplementationOnce(async () => {
      await next.promise;
      return Response.json({ enabled: true, credits: 1 });
    });
  vi.stubGlobal('fetch', http);
  const client = new QueryClient({ defaultOptions: { queries: { gcTime: Infinity } } });
  const { result, rerender } = renderHook(
    (epoch: number) => useBillingStatus(`session-${epoch}`, epoch, true),
    {
      initialProps: 1,
      wrapper: ({ children }) => <QueryClientProvider client={client}>{children}</QueryClientProvider>,
    },
  );

  await waitFor(() => expect(result.current?.credits).toBe(3));
  rerender(2);
  expect(result.current).toBeNull();
  next.release();
  await waitFor(() => expect(result.current?.credits).toBe(1));
  expect(http).toHaveBeenCalledTimes(2);
});

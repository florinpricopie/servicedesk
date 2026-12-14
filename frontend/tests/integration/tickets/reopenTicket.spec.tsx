import { act, cleanup, renderHook, waitFor } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { useTickets } from '../../../src/features/tickets';
import { gate } from '../../support/async';
import { ticketPayload, resolved, claimed } from '../../support/tickets';

afterEach(cleanup);

test('reopen keeps the selection on conflict and updates it on retry', async () => {
  const response = gate();
  const http = vi.fn()
    .mockResolvedValueOnce(Response.json({ message: 'Conflict' }, { status: 409 }))
    .mockImplementationOnce(async () => {
      await response.promise;
      return Response.json(ticketPayload(claimed));
    });
  vi.stubGlobal('fetch', http);
  const { result } = renderHook(useTickets);
  act(() => {
    result.current.selectTicket(resolved.id);
    result.current.receiveTicket(resolved);
  });
  await act(async () => { await result.current.changeTicket('session', 'reopen'); });
  expect(result.current.error).toBe('Conflict');
  expect(result.current.ticket).toEqual(resolved);
  act(() => { void result.current.changeTicket('session', 'reopen'); });
  expect(result.current.pendingAction).toBe('reopen');
  expect(http).toHaveBeenLastCalledWith('/api/tickets/1/reopen', expect.objectContaining({ method: 'POST' }));
  response.release();
  await waitFor(() => expect(result.current.ticket).toEqual(claimed));
  expect(result.current.pendingAction).toBeNull();
  expect(result.current.error).toBe('');
});

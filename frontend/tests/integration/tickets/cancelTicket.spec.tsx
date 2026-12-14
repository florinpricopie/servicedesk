import { act, cleanup, renderHook, waitFor } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { useTickets } from '../../../src/features/tickets';
import { gate } from '../../support/async';
import { ticketPayload, claimed, cancelled } from '../../support/tickets';

afterEach(cleanup);

test('cancel keeps the selection on conflict and updates it on retry', async () => {
  const response = gate();
  const http = vi.fn()
    .mockResolvedValueOnce(Response.json({ message: 'Conflict' }, { status: 409 }))
    .mockImplementationOnce(async () => {
      await response.promise;
      return Response.json(ticketPayload(cancelled));
    });
  vi.stubGlobal('fetch', http);
  const { result } = renderHook(useTickets);
  act(() => {
    result.current.selectTicket(claimed.id);
    result.current.receiveTicket(claimed);
  });
  await act(async () => { await result.current.changeTicket('session', 'cancel'); });
  expect(result.current.error).toBe('Conflict');
  expect(result.current.ticket).toEqual(claimed);
  act(() => { void result.current.changeTicket('session', 'cancel'); });
  expect(result.current.pendingAction).toBe('cancel');
  expect(http).toHaveBeenLastCalledWith('/api/tickets/1/cancel', expect.objectContaining({ method: 'POST' }));
  response.release();
  await waitFor(() => expect(result.current.ticket).toEqual(cancelled));
  expect(result.current.pendingAction).toBeNull();
  expect(result.current.error).toBe('');
});

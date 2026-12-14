import { act, cleanup, renderHook } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { useTickets } from '../../../src/features/tickets';
import { gate } from '../../support/async';
import { ticketPayload, claimed, open, resolved } from '../../support/tickets';

afterEach(cleanup);

test('a removal uses the newer list even when the older request fails', async () => {
  const older = gate();
  vi.stubGlobal('fetch', vi.fn()
    .mockImplementationOnce(async () => {
      await older.promise;
      return Response.json({ message: 'Obsolete failure' }, { status: 503 });
    })
    .mockResolvedValueOnce(Response.json([ticketPayload(claimed)])));
  const { result } = renderHook(useTickets);
  let removed!: Promise<boolean>;
  act(() => {
    result.current.selectTicket(open.id);
    result.current.receiveTicket(open);
    result.current.recordRemoval(open.id);
    removed = result.current.syncTickets('session', new AbortController().signal, vi.fn());
  });
  await act(async () => { await result.current.refresh('session'); });
  await act(async () => {
    older.release();
    expect(await removed).toBe(false);
  });
  expect(result.current.tickets).toEqual([claimed]);
  expect(result.current.ticket).toEqual(claimed);
  expect(result.current.error).toBe('');
});

test('a completed detail updates a pending list without losing a live event', async () => {
  const list = gate();
  const detail = gate();
  vi.stubGlobal('fetch', vi.fn()
    .mockImplementationOnce(async () => { await list.promise; return Response.json([ticketPayload(open)]); })
    .mockImplementationOnce(async () => { await detail.promise; return Response.json(ticketPayload(claimed)); }));
  const { result } = renderHook(useTickets);
  let refresh!: Promise<unknown>;
  let load!: Promise<void>;
  act(() => {
    result.current.selectTicket(open.id);
    refresh = result.current.refresh('session');
    load = result.current.loadDetails('session');
    result.current.receiveTicket({ ...open, id: 2 });
  });
  await act(async () => { detail.release(); await load; });
  expect(result.current.ticket).toEqual(claimed);
  await act(async () => { list.release(); await refresh; });
  expect(result.current.tickets).toEqual([{ ...open, id: 2 }, claimed]);
  expect(result.current.ticket).toEqual(claimed);
});

test('reset ignores a late write and detail from an earlier visit with the same token', async () => {
  const hold = gate();
  vi.stubGlobal('fetch', async () => { await hold.promise; return Response.json(ticketPayload(resolved)); });
  const { result } = renderHook(useTickets);
  act(() => { result.current.selectTicket(claimed.id); });
  let pending!: Promise<unknown>;
  act(() => {
    pending = Promise.all([result.current.loadDetails('session'), result.current.changeTicket('session', 'resolve')]);
    result.current.reset();
    result.current.selectTicket(open.id);
    result.current.receiveTicket(open);
  });
  await act(async () => { hold.release(); await pending; });
  expect(result.current.tickets).toEqual([open]);
  expect(result.current.ticket).toEqual(open);
  expect(result.current.detailLoading).toBe(false);
  expect(result.current.pendingAction).toBeNull();
});

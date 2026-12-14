import { configureStore } from '@reduxjs/toolkit';
import { act, cleanup, renderHook } from '@testing-library/react';
import { Provider } from 'react-redux';
import { afterEach, beforeEach, expect, test, vi } from 'vitest';
import { connectTicketHub } from '../../../src/app/realtime/ticketHub';
import { useWorkspaceRealtime } from '../../../src/app/realtime/useWorkspaceRealtime';
import { useConversation } from '../../../src/features/chat';
import { notificationsReducer, useNotifications } from '../../../src/features/notifications';
import { useTickets } from '../../../src/features/tickets';
import { ticketPayload, claimed, open } from '../../support/tickets';
import { gate } from '../../support/async';
import { messagePayload } from '../../support/messages';

vi.mock('../../../src/app/realtime/ticketHub', () => ({
  connectTicketHub: vi.fn(() => ({ select: vi.fn(), stop: vi.fn() })),
}));

beforeEach(() => { vi.useFakeTimers(); });
afterEach(() => {
  cleanup();
  vi.useRealTimers();
  vi.clearAllMocks();
});

const unavailable = () => Response.json({}, { status: 503 });
const message = { id: 5, ticketId: open.id, content: 'Hello', createdAt: open.createdAt, author: open.createdBy };

function setup() {
  const close = vi.fn();
  const store = configureStore({ reducer: { notifications: notificationsReducer } });
  const hook = renderHook(({ id, epoch }) => {
    const tickets = useTickets();
    const chat = useConversation();
    const inbox = useNotifications();
    const stale = useWorkspaceRealtime({ token: 'session', userId: 1, epoch, isCurrent: () => true }, id, {
      receiveMessage: chat.receiveMessage, refreshConversation: chat.refresh,
      receiveNotification: inbox.receiveNotification, refreshNotifications: inbox.refresh,
      receiveTicket: tickets.receiveTicket, recordRemoval: tickets.recordRemoval,
      syncTickets: signal => tickets.syncTickets('session', signal, close),
    });
    return { tickets, chat, inbox, stale };
  }, {
    initialProps: { id: open.id, epoch: 1 },
    wrapper: ({ children }) => <Provider store={store}>{children}</Provider>,
  });
  act(() => {
    hook.result.current.tickets.selectTicket(open.id);
    hook.result.current.tickets.receiveTicket(open);
    hook.result.current.chat.selectConversation(open.id);
  });
  const [, events, joined, reconnect] = vi.mocked(connectTicketHub).mock.calls[0];
  return { ...hook, events, joined, reconnect, close };
}

async function advance(ms: number) {
  await act(async () => { await vi.advanceTimersByTimeAsync(ms); });
}

test('reconnect retries only the failed read and replays notifications received during backoff', async () => {
  const http = vi.fn().mockResolvedValueOnce(Response.json([ticketPayload(claimed)]))
    .mockRejectedValueOnce(new TypeError('Failed to fetch'))
    .mockResolvedValueOnce(unavailable())
    .mockResolvedValueOnce(Response.json([]));
  vi.stubGlobal('fetch', http);
  const { result, events, reconnect } = setup();
  act(reconnect);
  await advance(499);
  expect(http).toHaveBeenCalledTimes(2);
  expect(result.current.tickets.ticket).toEqual(claimed);
  const notice = { id: 1, ticketId: open.id, createdAt: open.createdAt, message: 'New', readAt: null };
  act(() => events.NotificationCreated(notice));
  await advance(1);
  expect(http).toHaveBeenCalledTimes(3);
  await advance(1500);
  expect(http.mock.calls.map(([url]) => url)).toEqual([
    '/api/tickets', '/api/notifications', '/api/notifications', '/api/notifications',
  ]);
  expect(result.current.inbox.notifications).toEqual([notice]);
  expect(result.current.stale).toEqual([]);
});

test('exhausted removal leaves the selection open until manual recovery confirms it is gone', async () => {
  const http = vi.fn().mockImplementation(unavailable);
  vi.stubGlobal('fetch', http);
  const { result, events, close } = setup();
  act(() => events.TicketRemoved(open.id));
  await advance(10000);
  expect(http).toHaveBeenCalledTimes(3);
  expect(close).not.toHaveBeenCalled();
  expect(result.current.tickets.ticket).toEqual(open);
  expect(result.current.stale.map(r => r.label)).toEqual(['Requests']);
  http.mockResolvedValueOnce(Response.json([]));
  await act(async () => { result.current.stale[0].refresh(); });
  expect(close).toHaveBeenCalledWith(open.id);
  expect(result.current.tickets.selectedId).toBeNull();
  expect(result.current.stale).toEqual([]);
});

test('a live winning claim survives a retry of the removal snapshot', async () => {
  const http = vi.fn().mockResolvedValueOnce(unavailable()).mockResolvedValueOnce(Response.json([]));
  vi.stubGlobal('fetch', http);
  const { result, events, close } = setup();
  act(() => events.TicketRemoved(open.id));
  await advance(100);
  act(() => events.TicketUpdated(ticketPayload(claimed)));
  await advance(500);
  expect(close).not.toHaveBeenCalled();
  expect(result.current.tickets.tickets).toEqual([claimed]);
  expect(result.current.tickets.ticket).toEqual(claimed);
  expect(result.current.stale).toEqual([]);
});

test('a rejected join history read and an invalid inbox snapshot fail independently without retries', async () => {
  const http = vi.fn().mockResolvedValueOnce(Response.json([ticketPayload(claimed)]))
    .mockResolvedValueOnce(Response.json([{}]))
    .mockResolvedValueOnce(Response.json({}, { status: 403 }))
    .mockResolvedValueOnce(Response.json([messagePayload(message)]));
  vi.stubGlobal('fetch', http);
  const { result, joined, reconnect } = setup();
  act(() => { reconnect(); joined(open.id); });
  await advance(10000);
  expect(http).toHaveBeenCalledTimes(3);
  expect(result.current.stale.map(r => r.label)).toEqual(['Notifications', 'Messages']);
  await act(async () => { result.current.stale[1].refresh(); });
  expect(result.current.chat.messages).toEqual([message]);
  expect(result.current.stale.map(r => r.label)).toEqual(['Notifications']);
});

test('navigation cancels a scheduled history retry and the next join can recover', async () => {
  const http = vi.fn().mockResolvedValueOnce(unavailable())
    .mockResolvedValueOnce(unavailable()).mockResolvedValueOnce(Response.json([messagePayload({ ...message, ticketId: 2 })]));
  vi.stubGlobal('fetch', http);
  const { result, joined, rerender } = setup();
  act(() => joined(open.id));
  await advance(100);
  rerender({ id: 2, epoch: 1 });
  act(() => { result.current.chat.selectConversation(2); joined(2); });
  await advance(5000);
  expect(http.mock.calls.map(([url]) => url)).toEqual([
    '/api/tickets/1/messages', '/api/tickets/2/messages', '/api/tickets/2/messages',
  ]);
  expect(result.current.chat.messages).toEqual([{ ...message, ticketId: 2 }]);
  expect(result.current.stale).toEqual([]);
});

test('a replacement session cancels pending reads and ignores late failures even with the same token', async () => {
  const hold = gate();
  const http = vi.fn().mockImplementationOnce(async () => { await hold.promise; return unavailable(); })
    .mockResolvedValueOnce(unavailable());
  vi.stubGlobal('fetch', http);
  const { result, reconnect, rerender } = setup();
  act(reconnect);
  await advance(100);
  rerender({ id: open.id, epoch: 2 });
  expect(http.mock.calls[0][1].signal.aborted).toBe(true);
  hold.release();
  await advance(5000);
  expect(http).toHaveBeenCalledTimes(2);
  expect(result.current.stale).toEqual([]);
});

test('a newer reconnect cancels both obsolete retries without dropping the new snapshots', async () => {
  const http = vi.fn().mockResolvedValueOnce(unavailable()).mockResolvedValueOnce(unavailable())
    .mockResolvedValueOnce(Response.json([ticketPayload(claimed)])).mockResolvedValueOnce(Response.json([]));
  vi.stubGlobal('fetch', http);
  const { result, reconnect } = setup();
  act(reconnect);
  await advance(100);
  act(reconnect);
  await advance(5000);
  expect(http).toHaveBeenCalledTimes(4);
  expect(result.current.tickets.ticket).toEqual(claimed);
  expect(result.current.stale).toEqual([]);
});

test('foreground reads and writes report a failure once without background retries', async () => {
  const http = vi.fn().mockImplementation(unavailable);
  vi.stubGlobal('fetch', http);
  const { result } = setup();
  act(() => result.current.chat.changeDraft('Keep this draft'));
  await act(async () => {
    await result.current.chat.refresh('session', open.id);
    await result.current.chat.send('session');
  });
  await advance(5000);
  expect(http.mock.calls.map(([, options]) => options.method)).toEqual(['GET', 'POST']);
  expect(result.current.chat.draft).toBe('Keep this draft');
  expect(result.current.chat.error).toContain('503');
  expect(result.current.stale).toEqual([]);
});

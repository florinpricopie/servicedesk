import { cleanup, renderHook } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { connectTicketHub } from '../../../src/app/realtime/ticketHub';
import { useTicketHub } from '../../../src/app/realtime/useTicketHub';
import { ticketPayload, open } from '../../support/tickets';
import { messagePayload } from '../../support/messages';

vi.mock('../../../src/app/realtime/ticketHub', () => ({
  connectTicketHub: vi.fn(() => ({ select: vi.fn(), stop: vi.fn() })),
}));

afterEach(cleanup);

test('the hub skips invalid frames and delivers subsequent valid events', () => {
  const handlers = {
    onMessage: vi.fn(), onTicketUpdated: vi.fn(), onTicketRemoved: vi.fn(),
    onNotification: vi.fn(), onJoined: vi.fn(), onReconnected: vi.fn(),
  };
  renderHook(() => useTicketHub('session', 1, 1, open.id, handlers));
  const events = vi.mocked(connectTicketHub).mock.calls[0][1];
  const fields = { id: 1, ticketId: open.id, createdAt: open.createdAt };
  const message = { ...fields, author: open.createdBy, content: 'Hello' };
  const notification = { ...fields, message: 'New message', readAt: null };

  events.MessageCreated({ ...messagePayload(message), authorName: null });
  events.TicketUpdated({ ...ticketPayload(open), statusId: 99 });
  events.TicketRemoved(String(open.id));
  events.NotificationCreated({ ...notification, readAt: false });
  for (const handler of Object.values(handlers)) expect(handler).not.toHaveBeenCalled();

  events.MessageCreated({ ...messagePayload(message), role: 'Client' });
  events.TicketUpdated(ticketPayload(open));
  events.TicketRemoved(open.id);
  events.NotificationCreated(notification);
  expect(handlers.onMessage).toHaveBeenCalledWith(message);
  expect(handlers.onTicketUpdated).toHaveBeenCalledWith(open);
  expect(handlers.onTicketRemoved).toHaveBeenCalledWith(open.id);
  expect(handlers.onNotification).toHaveBeenCalledWith(notification);
});

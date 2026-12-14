import type { z } from 'zod';
import { useEffect, useRef } from 'react';
import { connectTicketHub } from './ticketHub';
import { TicketDtoSchema, TicketIdSchema, type Ticket } from '../../features/tickets';
import { MessageDtoSchema, type Message } from '../../features/chat';
import { NotificationDtoSchema, type Notification } from '../../features/notifications';

type Handlers = {
  onMessage: (message: Message) => void;
  onTicketUpdated: (ticket: Ticket) => void;
  onTicketRemoved: (id: number) => void;
  onNotification: (notification: Notification) => void;
  onJoined: (ticketId: number) => void;
  onReconnected: () => void;
};

export function useTicketHub(token: string, userId: number | null, sessionKey: number, activeTicketId: number | null, handlers: Handlers) {
  const latest = useRef({ token, userId, sessionKey, activeTicketId, handlers });
  latest.current = { token, userId, sessionKey, activeTicketId, handlers };
  const connection = useRef<ReturnType<typeof connectTicketHub> | null>(null);

  useEffect(() => {
    if (!token || userId === null) return;
    let disposed = false;
    const isCurrent = () => !disposed && latest.current.token === token && latest.current.userId === userId && latest.current.sessionKey === sessionKey;

    // Ignore stale or malformed frames without interrupting later events.
    function validated<T>(schema: z.ZodType<T>, handle: (value: T) => void) {
      return (value: unknown) => {
        if (!isCurrent()) return;
        const result = schema.safeParse(value);
        if (result.success) handle(result.data);
      };
    }

    const hub = connectTicketHub(token, {
      MessageCreated: validated(MessageDtoSchema, message => latest.current.handlers.onMessage(message)),
      TicketUpdated: validated(TicketDtoSchema, ticket => latest.current.handlers.onTicketUpdated(ticket)),
      TicketRemoved: validated(TicketIdSchema, id => latest.current.handlers.onTicketRemoved(id)),
      NotificationCreated: validated(NotificationDtoSchema, item => latest.current.handlers.onNotification(item)),
    }, id => {
      // Refresh after joining to fill any gap between loading and subscribing.
      if (isCurrent() && latest.current.activeTicketId === id) latest.current.handlers.onJoined(id);
    }, () => {
      if (isCurrent()) latest.current.handlers.onReconnected();
    });
    connection.current = hub;
    void hub.select(latest.current.activeTicketId);
    return () => {
      disposed = true;
      connection.current = null;
      hub.stop();
    };
  }, [token, userId, sessionKey]);

  useEffect(() => { void connection.current?.select(activeTicketId); }, [activeTicketId]);
}

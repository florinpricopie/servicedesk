import { useEffect, useRef } from 'react';
import { HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import type { Message } from '../../features/chat/types';
import type { Notification } from '../../features/notifications/types';
import type { Ticket } from '../../features/tickets/types';

type Handlers = {
  onMessage: (message: Message) => void;
  onTicketUpdated: (ticket: Ticket) => void;
  onTicketRemoved: (id: number) => void;
  onNotification: (notification: Notification) => void;
  onJoined: (ticketId: number) => void;
  onReconnected: () => void;
};

// One connection owns its group membership. Serializing changes ensures that
// an in-flight JoinTicket is followed by LeaveTicket if the user navigates away.
export function useTicketHub(token: string, userId: number | null, sessionKey: number, activeTicketId: number | null, handlers: Handlers) {
  const latest = useRef({ token, userId, sessionKey, activeTicketId, handlers });
  latest.current = { token, userId, sessionKey, activeTicketId, handlers };
  const requestSync = useRef<() => void>(() => {});

  useEffect(() => {
    if (!token || userId === null) return;
    const hub = new HubConnectionBuilder().withUrl('/hubs/tickets', { accessTokenFactory: () => token })
      .withAutomaticReconnect().configureLogging(LogLevel.Warning).build();
    let disposed = false;
    let joined: number | null = null;
    let epoch = 0;
    let syncing = false;
    let requested = false;

    const sync = () => {
      requested = true;
      if (syncing) return;
      syncing = true;
      void (async () => {
        try {
          while (requested && !disposed) {
            requested = false;
            while (!disposed && hub.state === HubConnectionState.Connected) {
              const target = latest.current.activeTicketId;
              if (joined === target) break;
              const operationEpoch = epoch;
              if (joined !== null) {
                await hub.invoke('LeaveTicket', joined);
                if (disposed || operationEpoch !== epoch) break;
                joined = null;
              } else if (target !== null) {
                await hub.invoke('JoinTicket', target);
                if (disposed || operationEpoch !== epoch) break;
                joined = target;
                // Fetch after subscribing: the response fills any gap while
                // messages that arrive concurrently are merged by ID.
                if (latest.current.activeTicketId === target) latest.current.handlers.onJoined(target);
              }
            }
          }
        } catch {
          // If the connection drops, onreconnected requests a fresh sync. A
          // rejected join (e.g. access denied) must not retry indefinitely.
        } finally {
          syncing = false;
          if (requested && !disposed && hub.state === HubConnectionState.Connected) sync();
        }
      })();
    };
    requestSync.current = sync;

    const isCurrent = () => !disposed && latest.current.token === token && latest.current.userId === userId && latest.current.sessionKey === sessionKey;
    const onMessage = (message: Message) => { if (isCurrent()) latest.current.handlers.onMessage(message); };
    const onTicketUpdated = (ticket: Ticket) => { if (isCurrent()) latest.current.handlers.onTicketUpdated(ticket); };
    const onTicketRemoved = (id: number) => { if (isCurrent()) latest.current.handlers.onTicketRemoved(id); };
    const onNotification = (notification: Notification) => { if (isCurrent()) latest.current.handlers.onNotification(notification); };
    hub.on('MessageCreated', onMessage);
    hub.on('TicketUpdated', onTicketUpdated);
    hub.on('TicketRemoved', onTicketRemoved);
    hub.on('NotificationCreated', onNotification);
    hub.onreconnecting(() => { epoch++; joined = null; });
    hub.onreconnected(() => {
      if (!isCurrent()) return;
      epoch++;
      joined = null;
      sync();
      latest.current.handlers.onReconnected();
    });
    hub.start().then(() => { if (!disposed) sync(); }).catch(() => {});
    return () => {
      disposed = true;
      epoch++;
      requestSync.current = () => {};
      hub.off('MessageCreated', onMessage);
      hub.off('TicketUpdated', onTicketUpdated);
      hub.off('TicketRemoved', onTicketRemoved);
      hub.off('NotificationCreated', onNotification);
      void hub.stop();
    };
  }, [token, userId, sessionKey]);

  useEffect(() => { requestSync.current(); }, [activeTicketId]);
}

import type { Message } from '../../features/chat';
import type { Notification } from '../../features/notifications';
import type { Ticket } from '../../features/tickets';
import { useSnapshotRecovery, type RealtimeSession } from './useSnapshotRecovery';
import { useTicketHub } from './useTicketHub';

type Operations = {
  receiveMessage: (message: Message) => void;
  receiveTicket: (ticket: Ticket) => void;
  recordRemoval: (id: number) => void;
  receiveNotification: (notification: Notification) => void;
  refreshConversation: (token: string, id: number, signal: AbortSignal) => Promise<unknown>;
  syncTickets: (signal: AbortSignal) => Promise<unknown>;
  refreshNotifications: (token: string, signal: AbortSignal) => Promise<unknown>;
};

// The transport owns one connection; this adapter routes events to module actions.
export function useWorkspaceRealtime(session: RealtimeSession, activeTicketId: number | null, operations: Operations) {
  const { token, userId, epoch, isCurrent } = session;
  const tickets = useSnapshotRecovery(session, operations.syncTickets);
  const inbox = useSnapshotRecovery(session, signal => operations.refreshNotifications(token, signal));
  const chat = useSnapshotRecovery(session, async signal => {
    if (activeTicketId !== null) await operations.refreshConversation(token, activeTicketId, signal);
  }, activeTicketId);

  useTicketHub(token, userId, epoch, activeTicketId, {
    onMessage: (incoming) => { if (isCurrent() && incoming.ticketId === activeTicketId) operations.receiveMessage(incoming); },
    onTicketUpdated: (updated) => { if (isCurrent()) operations.receiveTicket(updated); },
    onTicketRemoved: (id) => {
      if (!isCurrent()) return;
      operations.recordRemoval(id);
      void tickets.refresh();
    },
    onNotification: (incoming) => { if (isCurrent()) operations.receiveNotification(incoming); },
    onJoined: (id) => {
      if (id === activeTicketId) void chat.refresh();
    },
    onReconnected: () => {
      void tickets.refresh();
      void inbox.refresh();
    },
  });

  return [
    { label: 'Requests', ...tickets },
    { label: 'Notifications', ...inbox },
    { label: 'Messages', ...chat },
  ].filter(resource => resource.notice);
}

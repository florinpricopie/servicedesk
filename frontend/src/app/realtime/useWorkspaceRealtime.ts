import type { Message } from '../../features/chat/types';
import type { Notification } from '../../features/notifications/types';
import type { Ticket } from '../../features/tickets/types';
import { useTicketHub } from './useTicketHub';

type Session = { token: string; userId: number | null; epoch: number; isCurrent: () => boolean };
type Operations = {
  receiveMessage: (message: Message) => void;
  receiveTicket: (ticket: Ticket) => void;
  removeTicket: (token: string, id: number) => Promise<unknown>;
  receiveNotification: (notification: Notification) => void;
  refreshConversation: (token: string, id: number, background: boolean) => Promise<unknown>;
  refreshWorkspace: (token: string) => Promise<unknown>;
};

// The transport owns one connection; this adapter routes events to module actions.
export function useWorkspaceRealtime(session: Session, activeTicketId: number | null, operations: Operations) {
  const { token, userId, epoch, isCurrent } = session;
  useTicketHub(token, userId, epoch, activeTicketId, {
    onMessage: (incoming) => { if (isCurrent() && incoming.ticketId === activeTicketId) operations.receiveMessage(incoming); },
    onTicketUpdated: (updated) => { if (isCurrent()) operations.receiveTicket(updated); },
    onTicketRemoved: (id) => { if (isCurrent()) void operations.removeTicket(token, id).catch(() => {}); },
    onNotification: (incoming) => { if (isCurrent()) operations.receiveNotification(incoming); },
    onJoined: (id) => {
      if (isCurrent() && id === activeTicketId) void operations.refreshConversation(token, id, true).catch(() => {});
    },
    onReconnected: () => { if (isCurrent()) void operations.refreshWorkspace(token).catch(() => {}); },
  });
}

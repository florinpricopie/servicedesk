import { TicketStatus } from '../../../shared/contracts/ticketStatus.js';
import type { Ticket } from '../../tickets/types.js';

export type ConversationAccess = 'locked' | 'readOnly' | 'writable';

export function conversationAccess(userId: number, ticket: Ticket | null): ConversationAccess {
  if (!ticket?.assignedTo) return 'locked';
  if (ticket.createdBy.id !== userId && ticket.assignedTo.id !== userId) return 'locked';
  return ticket.status.id === TicketStatus.InProgress ? 'writable' : 'readOnly';
}

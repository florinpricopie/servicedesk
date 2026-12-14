import type { User } from '../../auth/types.js';
import { TicketStatus } from '../../../shared/contracts/ticketStatus.js';
import type { Ticket, TicketAction } from '../types.js';

type Viewer = Pick<User, 'id' | 'role'>;

// Declaration order is display order. Each rule is evaluated independently.
const rules: Record<TicketAction, (user: Viewer, ticket: Ticket) => boolean> = {
  assign: (user, ticket) => user.role === 'Agent' && ticket.status.id === TicketStatus.Open,
  resolve: (user, ticket) => user.role === 'Agent'
    && ticket.status.id === TicketStatus.InProgress && ticket.assignedTo?.id === user.id,
  reopen: (user, ticket) => user.role === 'Agent'
    && ticket.status.id === TicketStatus.Resolved && ticket.assignedTo?.id === user.id,
  cancel: (user, ticket) => user.role === 'Client'
    && ticket.status.id === TicketStatus.InProgress && ticket.createdBy.id === user.id && ticket.assignedTo !== null,
};
const actionOrder = Object.keys(rules) as TicketAction[];

export function availableTicketActions(user: Viewer, ticket: Ticket | null): TicketAction[] {
  return ticket ? actionOrder.filter(action => rules[action](user, ticket)) : [];
}

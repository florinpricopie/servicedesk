import { ticketNumber } from '../../../shared/utils/format.js';
import type { PriorityFilter, Ticket, TicketFilter } from '../types.js';

export function filterTickets(tickets: Ticket[], query: string, filter: TicketFilter, priority: PriorityFilter = 'All') {
  const search = query.toLowerCase();
  return tickets.filter((item) =>
    (priority === 'All' || item.priority === priority) &&
    (filter === 'All' || item.status.id === filter) &&
    `${item.title} ${item.description} ${item.category} ${ticketNumber(item.id)}`.toLowerCase().includes(search),
  );
}

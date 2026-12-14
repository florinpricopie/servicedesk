import type { Ticket } from '../../src/features/tickets/types.js';
import { TicketStatus, ticketStatusDescriptors } from '../../src/shared/contracts/ticketStatus.js';

export const open: Ticket = {
  id: 1, title: 'Printer offline', description: 'Paper jam', category: 'Hardware',
  priority: 'Low', status: ticketStatusDescriptors[TicketStatus.Open], createdAt: '2026-11-13T10:00:00Z',
  createdBy: { id: 10, name: 'Demo Client' }, assignedTo: null,
};
export const claimed = {
  ...open, status: ticketStatusDescriptors[TicketStatus.InProgress], assignedTo: { id: 20, name: 'Demo Agent' },
};
export const resolved = { ...claimed, status: ticketStatusDescriptors[TicketStatus.Resolved] };

export const cancelled = { ...claimed, status: ticketStatusDescriptors[TicketStatus.Cancelled] };

export function ticketPayload({ status, createdBy, assignedTo, ...ticket }: Ticket) {
  return {
    ...ticket,
    statusId: status.id,
    status: status.code,
    createdById: createdBy.id,
    createdByName: createdBy.name,
    assignedToId: assignedTo?.id ?? null,
    assignedToName: assignedTo?.name ?? null,
  };
}

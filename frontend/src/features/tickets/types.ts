import type { TicketStatus } from '../../shared/contracts/ticketStatus.js';
export { TicketStatus, ticketStatusDescriptors, ticketStatuses, isTicketStatus } from '../../shared/contracts/ticketStatus.js';
export type TicketFilter = 'All' | TicketStatus;
export type Priority = 'Low' | 'Medium' | 'High';

export type Ticket = {
  id: number;
  title: string;
  description: string;
  category: string;
  priority: Priority;
  statusId: TicketStatus;
  createdAt: string;
  createdById: number;
  createdByName: string;
  assignedToId: number | null;
  assignedToName: string | null;
};

export type NewTicket = {
  title: string;
  description: string;
  category: string;
  priority: Priority;
};

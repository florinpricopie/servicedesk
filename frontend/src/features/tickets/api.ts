import { isTicketStatus, type NewTicket, type Ticket, type TicketStatus } from './types';
import { request } from '../../shared/api/http';

function validateTicket(ticket: Ticket): Ticket {
  if (!isTicketStatus(ticket.statusId)) throw new Error('The server returned an unknown ticket status.');
  return ticket;
}

export const ticketsApi = {
  list: (token: string) => request<Ticket[]>('/api/tickets', { token }).then(items => items.map(validateTicket)),
  get: (token: string, id: number) => request<Ticket>(`/api/tickets/${id}`, { token }).then(validateTicket),
  create: (token: string, ticket: NewTicket) => request<Ticket>('/api/tickets', { method: 'POST', body: ticket, token }).then(validateTicket),
  assign: (token: string, id: number) => request<Ticket>(`/api/tickets/${id}/assign`, { method: 'POST', token }).then(validateTicket),
  setStatus: (token: string, id: number, status: TicketStatus) => request<Ticket>(`/api/tickets/${id}/status`, { method: 'PATCH', body: { statusId: status }, token }).then(validateTicket),
};

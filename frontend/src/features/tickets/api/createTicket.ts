import { request } from '../../../shared/api/http';
import { TicketDtoSchema } from './contracts/ticketDto';
import type { NewTicket } from '../types';

export function createTicket(token: string, ticket: NewTicket) {
  return request('/api/tickets', TicketDtoSchema, { method: 'POST', body: ticket, token });
}

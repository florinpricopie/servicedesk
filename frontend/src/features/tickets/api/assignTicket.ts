import { request } from '../../../shared/api/http';
import { TicketDtoSchema } from './contracts/ticketDto';

export function assignTicket(token: string, id: number) {
  return request(`/api/tickets/${id}/assign`, TicketDtoSchema, { method: 'POST', token });
}

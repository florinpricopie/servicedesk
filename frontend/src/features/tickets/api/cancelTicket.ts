import { request } from '../../../shared/api/http';
import { TicketDtoSchema } from './contracts/ticketDto';

export function cancelTicket(token: string, id: number) {
  return request(`/api/tickets/${id}/cancel`, TicketDtoSchema, { method: 'POST', token });
}

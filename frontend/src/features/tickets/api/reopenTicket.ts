import { request } from '../../../shared/api/http';
import { TicketDtoSchema } from './contracts/ticketDto';

export function reopenTicket(token: string, id: number) {
  return request(`/api/tickets/${id}/reopen`, TicketDtoSchema, { method: 'POST', token });
}

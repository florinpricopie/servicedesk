import { request } from '../../../shared/api/http';
import { TicketDtoSchema } from './contracts/ticketDto';
import { TicketStatus } from '../../../shared/contracts/ticketStatus';

export function resolveTicket(token: string, id: number) {
  return request(`/api/tickets/${id}/status`, TicketDtoSchema, {
    method: 'PATCH', body: { statusId: TicketStatus.Resolved }, token,
  });
}

import { readSnapshot } from '../../../shared/api/readSnapshot';
import { request } from '../../../shared/api/http';
import { TicketDtoSchema } from './contracts/ticketDto';

export const ticketQueries = {
  list: (token: string, recovery?: AbortSignal, isLatest?: () => boolean) =>
    readSnapshot('/api/tickets', TicketDtoSchema.array(), token, recovery, isLatest),
  get: (token: string, id: number) => request(`/api/tickets/${id}`, TicketDtoSchema, { token }),
};

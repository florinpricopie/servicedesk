import { readSnapshot } from '../../../shared/api/readSnapshot';
import { MessageDtoSchema } from './contracts/messageDto';

export function listMessages(token: string, ticketId: number, recovery?: AbortSignal) {
  return readSnapshot(`/api/tickets/${ticketId}/messages`, MessageDtoSchema.array(), token, recovery);
}

import { request } from '../../../shared/api/http';
import { MessageDtoSchema } from './contracts/messageDto';

export function sendMessage(token: string, ticketId: number, content: string) {
  return request(`/api/tickets/${ticketId}/messages`, MessageDtoSchema, {
    method: 'POST', body: { content }, token,
  });
}

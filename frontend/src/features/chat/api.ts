import type { Message } from './types';
import { request } from '../../shared/api/http';

export const chatApi = {
  list: (token: string, id: number) => request<Message[]>(`/api/tickets/${id}/messages`, { token }),
  send: (token: string, id: number, content: string) => request<Message>(`/api/tickets/${id}/messages`, { method: 'POST', body: { content }, token }),
};

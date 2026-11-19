import type { Notification } from './types';
import { request } from '../../shared/api/http';

export const notificationsApi = {
  list: (token: string) => request<Notification[]>('/api/notifications', { token }),
  markRead: (token: string, id: number) => request<void>(`/api/notifications/${id}/read`, { method: 'POST', token }),
};

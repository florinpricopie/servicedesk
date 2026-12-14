import { z } from 'zod';
import { request } from '../../../shared/api/http';

export function markNotificationRead(token: string, id: number) {
  return request(`/api/notifications/${id}/read`, z.void(), { method: 'POST', token });
}

import { readSnapshot } from '../../../shared/api/readSnapshot';
import { NotificationDtoSchema } from './contracts/notificationDto';

export function listNotifications(token: string, recovery?: AbortSignal, isLatest?: () => boolean) {
  return readSnapshot('/api/notifications', NotificationDtoSchema.array(), token, recovery, isLatest);
}

import type { Notification } from '../types.js';

export type NotificationChange =
  | { type: 'add'; value: Notification }
  | { type: 'read'; id: number; readAt: string };

export function applyNotificationChanges(items: Notification[], changes: NotificationChange[]) {
  return changes.reduce((current, change) => {
    if (change.type === 'add') return current.some((item) => item.id === change.value.id) ? current : [change.value, ...current];
    return current.map((item) => item.id === change.id ? { ...item, readAt: change.readAt } : item);
  }, items);
}

import { expect, test } from '@playwright/test';
import { NotificationDtoSchema } from '../../../src/features/notifications/api/contracts/notificationDto.js';

test('notifications distinguish an unread item from an incomplete payload', () => {
  const fields = { id: 1, ticketId: 7, message: 'New message', createdAt: '2026-01-02T03:04:05Z' };
  const unread = { ...fields, readAt: null };
  expect(NotificationDtoSchema.parse(unread)).toEqual(unread);
  expect(NotificationDtoSchema.safeParse(fields).success).toBe(false);
  expect(NotificationDtoSchema.array().safeParse([unread, fields]).success).toBe(false);
});

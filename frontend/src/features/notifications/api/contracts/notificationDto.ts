import { z } from 'zod';

export const NotificationDtoSchema = z.object({
  id: z.int(),
  ticketId: z.int(),
  message: z.string(),
  createdAt: z.string(),
  readAt: z.string().nullable(),
});

export type NotificationDto = z.infer<typeof NotificationDtoSchema>;

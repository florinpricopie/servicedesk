import { z } from 'zod';

export const MessageDtoSchema = z.object({
  id: z.int(),
  ticketId: z.int(),
  authorId: z.int(),
  authorName: z.string(),
  content: z.string(),
  createdAt: z.string(),
}).transform(({ authorId, authorName, ...message }) => ({
  ...message,
  author: { id: authorId, name: authorName },
}));

export type MessageDto = z.infer<typeof MessageDtoSchema>;

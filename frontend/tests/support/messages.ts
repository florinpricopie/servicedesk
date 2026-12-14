import type { Message } from '../../src/features/chat/types.js';

export function messagePayload({ author, ...message }: Message) {
  return { ...message, authorId: author.id, authorName: author.name };
}

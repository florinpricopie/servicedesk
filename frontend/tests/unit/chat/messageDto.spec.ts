import { expect, test } from '@playwright/test';
import { MessageDtoSchema } from '../../../src/features/chat/api/contracts/messageDto.js';

const fields = { id: 12, ticketId: 8, content: 'Hello', createdAt: '2026-01-02T03:04:05Z' };
const author = { id: 11, name: 'Alex' };
const payload = { ...fields, authorId: 11, authorName: 'Alex' };

test('messages map flat .NET author fields to the public author summary', () => {
  expect(MessageDtoSchema.parse({ ...payload, role: 'Client' })).toStrictEqual({ ...fields, author });
});

test('a message requires both author fields', () => {
  expect(() => MessageDtoSchema.parse({ ...payload, authorId: null })).toThrow(/authorId/);
  expect(() => MessageDtoSchema.parse({ ...payload, authorName: undefined })).toThrow(/authorName/);
});

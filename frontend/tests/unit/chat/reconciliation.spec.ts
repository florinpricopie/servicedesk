import { expect, test } from '@playwright/test';
import { mergeMessages } from '../../../src/features/chat/model/reconciliation.js';
import type { Message } from '../../../src/features/chat/types.js';

const first: Message = { id: 1, ticketId: 10, author: { id: 20, name: 'Demo Agent' }, content: 'First reply', createdAt: '2026-11-13T10:00:00Z' };
const next = { ...first, id: 2, content: 'Live reply' };

test('message snapshots preserve concurrent live replies and deduplicate HTTP echoes', () => {
  const snapshot = [first, first];
  const current = [first, next, next];
  expect(mergeMessages(snapshot, current, 10)).toEqual([first, next]);
  expect(snapshot).toEqual([first, first]);
  expect(current).toEqual([first, next, next]);
});

test('message reconciliation respects server order and excludes other conversations', () => {
  const other = { ...first, id: 3, ticketId: 11 };
  expect(mergeMessages([first, next, other], [next, first, other], 10)).toEqual([first, next]);
  expect(mergeMessages([], [other], 10)).toEqual([]);
});

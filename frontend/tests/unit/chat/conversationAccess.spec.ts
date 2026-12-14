import { expect, test } from '@playwright/test';
import { conversationAccess } from '../../../src/features/chat/model/conversationAccess.js';
import { cancelled, claimed, open, resolved } from '../../support/tickets.js';

test('a missing or unassigned ticket has no active conversation', () => {
  expect(conversationAccess(open.createdBy.id, null)).toBe('locked');
  expect(conversationAccess(open.createdBy.id, open)).toBe('locked');
});

test('both participants can send while in progress and still read afterwards', () => {
  for (const id of [claimed.createdBy.id, claimed.assignedTo.id]) {
    expect(conversationAccess(id, claimed)).toBe('writable');
    expect(conversationAccess(id, cancelled)).toBe('readOnly');
    expect(conversationAccess(id, resolved)).toBe('readOnly');
  }
});

test('an unrelated user cannot read a conversation at any stage', () => {
  expect(conversationAccess(99, claimed)).toBe('locked');
  expect(conversationAccess(99, cancelled)).toBe('locked');
  expect(conversationAccess(99, resolved)).toBe('locked');
});

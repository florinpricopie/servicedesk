import { expect, test } from '@playwright/test';
import { notificationsSlice } from '../../../src/features/notifications/state/notificationsSlice.js';
import type { Notification } from '../../../src/features/notifications/types.js';

const { actions, reducer } = notificationsSlice;
const incoming: Notification = {
  id: 1, ticketId: 2, message: 'There is an update on your request.',
  createdAt: '2026-11-19T10:00:00Z', readAt: null,
};
const readAt = '2026-11-19T10:01:00Z';

test('a refresh replays live notifications and read actions in order', () => {
  let state = reducer(undefined, actions.refreshStarted('refresh'));
  state = reducer(state, actions.notificationReceived(incoming));
  state = reducer(state, actions.notificationRead({ id: incoming.id, readAt }));
  state = reducer(state, actions.refreshSucceeded({ requestId: 'refresh', items: [incoming] }));

  expect(state.items).toEqual([{ ...incoming, readAt }]);
  expect(state.pending).toEqual({});
});

test('logout clears notifications and invalidates the previous session refresh', () => {
  let state = reducer(undefined, actions.notificationReceived(incoming));
  state = reducer(state, actions.refreshStarted('old-session'));
  state = reducer(state, actions.sessionCleared());
  state = reducer(state, actions.refreshStarted('new-session'));
  const afterOldResponse = reducer(state, actions.refreshSucceeded({ requestId: 'old-session', items: [incoming] }));

  expect(afterOldResponse).toBe(state);
  expect(afterOldResponse).toEqual({ items: [], pending: { 'new-session': [] }, generation: 1 });
});

test('a delayed inbox cannot replace a newer snapshot after recovery', () => {
  let state = reducer(undefined, actions.refreshStarted('first'));
  state = reducer(state, actions.refreshStarted('second'));
  state = reducer(state, actions.refreshSucceeded({ requestId: 'second', items: [incoming] }));
  state = reducer(state, actions.refreshSucceeded({ requestId: 'first', items: [] }));
  expect(state.items).toEqual([incoming]);
  expect(state.pending).toEqual({});
});

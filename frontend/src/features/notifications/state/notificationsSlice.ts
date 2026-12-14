import { createSlice, type PayloadAction } from '@reduxjs/toolkit';
import { applyNotificationChanges, type NotificationChange } from '../model/reconciliation.js';
import type { Notification } from '../types.js';

type NotificationsState = {
  items: Notification[];
  pending: Record<string, NotificationChange[]>;
  generation: number;
};

const initialState: NotificationsState = { items: [], pending: {}, generation: 0 };

function recordChange(state: NotificationsState, change: NotificationChange) {
  for (const changes of Object.values(state.pending)) changes.push(change);
  state.items = applyNotificationChanges(state.items, [change]);
}

export const notificationsSlice = createSlice({
  name: 'notifications',
  initialState,
  reducers: {
    refreshStarted(state, { payload: requestId }: PayloadAction<string>) {
      // A newer refresh supersedes the older snapshot and its replay buffer.
      state.pending = { [requestId]: [] };
    },
    refreshSucceeded(state, { payload }: PayloadAction<{ requestId: string; items: Notification[] }>) {
      const changes = state.pending[payload.requestId];
      if (!changes) return;
      state.items = applyNotificationChanges(payload.items, changes);
      delete state.pending[payload.requestId];
    },
    refreshFailed(state, { payload: requestId }: PayloadAction<string>) {
      delete state.pending[requestId];
    },
    notificationReceived(state, { payload: value }: PayloadAction<Notification>) {
      recordChange(state, { type: 'add', value });
    },
    notificationRead(state, { payload }: PayloadAction<{ id: number; readAt: string }>) {
      recordChange(state, { type: 'read', ...payload });
    },
    sessionCleared(state) {
      return { ...initialState, generation: state.generation + 1 };
    },
  },
  selectors: {
    selectNotifications: (state) => state.items,
    selectGeneration: (state) => state.generation,
    selectPending: (state) => state.pending,
  },
});

export const notificationsReducer = notificationsSlice.reducer;

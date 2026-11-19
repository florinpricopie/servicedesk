import { nanoid } from '@reduxjs/toolkit';
import { useCallback } from 'react';
import { useDispatch, useSelector, useStore } from 'react-redux';
import { notificationsApi } from './api';
import { notificationsSlice } from './notificationsSlice';
import type { Notification } from './types';

const { selectNotifications, selectGeneration } = notificationsSlice.selectors;
const actions = notificationsSlice.actions;

export function useNotifications() {
  const dispatch = useDispatch();
  const store = useStore<Parameters<typeof selectGeneration>[0]>();
  const notifications = useSelector(selectNotifications);

  const reset = useCallback(() => {
    dispatch(actions.sessionCleared());
  }, [dispatch]);

  const receiveNotification = useCallback((value: Notification) => {
    dispatch(actions.notificationReceived(value));
  }, [dispatch]);

  const refresh = useCallback(async (token: string) => {
    const requestId = nanoid();
    dispatch(actions.refreshStarted(requestId));
    try {
      const items = await notificationsApi.list(token);
      dispatch(actions.refreshSucceeded({ requestId, items }));
    } catch (error) {
      dispatch(actions.refreshFailed(requestId));
      throw error;
    }
  }, [dispatch]);

  const markAsRead = useCallback(async (token: string, notification: Notification) => {
    if (notification.readAt) return true;
    const generation = selectGeneration(store.getState());
    await notificationsApi.markRead(token, notification.id);
    if (generation !== selectGeneration(store.getState())) return false;
    dispatch(actions.notificationRead({ id: notification.id, readAt: new Date().toISOString() }));
    return true;
  }, [dispatch, store]);

  const unread = notifications.filter((item) => !item.readAt).length;
  return { notifications, unread, refresh, receiveNotification, markAsRead, reset };
}

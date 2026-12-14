import { configureStore } from '@reduxjs/toolkit';
import { act, cleanup, renderHook } from '@testing-library/react';
import { Provider } from 'react-redux';
import { afterEach, expect, test, vi } from 'vitest';
import { notificationsReducer, useNotifications, type Notification } from '../../../src/features/notifications';
import { gate } from '../../support/async';

afterEach(cleanup);

test('a late read acknowledgement cannot mark an item in the next session', async () => {
  const item: Notification = {
    id: 1, ticketId: 7, message: 'New message', createdAt: '2026-11-19T10:00:00Z', readAt: null,
  };
  const response = gate();
  const http = vi.fn(async () => {
    await response.promise;
    return new Response(null, { status: 204 });
  });
  vi.stubGlobal('fetch', http);
  const store = configureStore({ reducer: { notifications: notificationsReducer } });
  const { result } = renderHook(useNotifications, {
    wrapper: ({ children }) => <Provider store={store}>{children}</Provider>,
  });

  act(() => result.current.receiveNotification(item));
  const pending = result.current.markAsRead('session', item);
  expect(http).toHaveBeenCalledWith('/api/notifications/1/read', expect.objectContaining({ method: 'POST' }));
  act(() => {
    result.current.reset();
    result.current.receiveNotification(item);
  });
  await act(async () => {
    response.release();
    expect(await pending).toBe(false);
  });

  expect(result.current.notifications).toEqual([item]);
  expect(result.current.unread).toBe(1);
});

import { act, cleanup, renderHook } from '@testing-library/react';
import { afterEach, expect, test, vi } from 'vitest';
import { useConversation, type Message } from '../../../src/features/chat';
import { gate } from '../../support/async';
import { messagePayload } from '../../support/messages';

afterEach(cleanup);

test('a late send response preserves the next draft and does not duplicate a live message', async () => {
  const message: Message = {
    id: 1, ticketId: 7, content: 'First', author: { id: 2, name: 'Demo' }, createdAt: '2026-11-19T10:00:00Z',
  };
  const response = gate();
  const http = vi.fn(async () => {
    await response.promise;
    return Response.json(messagePayload(message));
  });
  vi.stubGlobal('fetch', http);
  const { result } = renderHook(useConversation);
  act(() => {
    result.current.selectConversation(message.ticketId);
    result.current.changeDraft('First');
  });

  let sent!: Promise<void>;
  act(() => { sent = result.current.send('session'); });
  expect(http).toHaveBeenCalledWith('/api/tickets/7/messages', expect.objectContaining({
    method: 'POST', body: JSON.stringify({ content: 'First' }),
  }));
  act(() => {
    result.current.receiveMessage(message);
    result.current.changeDraft('Second');
  });
  await act(async () => {
    response.release();
    await sent;
  });

  expect(result.current.error).toBe('');
  expect(result.current.messages).toEqual([message]);
  expect(result.current.draft).toBe('Second');
  expect(result.current.sending).toBe(false);
});

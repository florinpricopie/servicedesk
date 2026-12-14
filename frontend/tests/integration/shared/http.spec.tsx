import { expect, test, vi } from 'vitest';
import { listNotifications } from '../../../src/features/notifications/api/listNotifications';
import { markNotificationRead } from '../../../src/features/notifications/api/markNotificationRead';
import { ticketQueries } from '../../../src/features/tickets/api/ticketQueries';
import { ticketPayload, open } from '../../support/tickets';

const invalidResponse = 'The server returned an invalid response.';

test('an unexpected list shape or one invalid ticket rejects the whole snapshot', async () => {
  vi.stubGlobal('fetch', vi.fn()
    .mockResolvedValueOnce(Response.json(ticketPayload(open)))
    .mockResolvedValueOnce(Response.json([ticketPayload(open), { ...ticketPayload(open), title: null }]))
    .mockResolvedValueOnce(Response.json([ticketPayload(open), { ...ticketPayload(open), statusId: 99 }])));
  await expect(ticketQueries.list('session')).rejects.toThrow(invalidResponse);
  await expect(ticketQueries.list('session')).rejects.toThrow(invalidResponse);
  await expect(ticketQueries.list('session')).rejects.toThrow('The server returned an unknown ticket status.');
});

test('only an endpoint expecting an empty acknowledgement accepts 204', async () => {
  vi.stubGlobal('fetch', async () => new Response(null, { status: 204 }));
  await expect(markNotificationRead('session', 1)).resolves.toBeUndefined();
  await expect(listNotifications('session')).rejects.toThrow(invalidResponse);
});

test('invalid JSON and malformed HTTP errors do not expose parsing details in the UI', async () => {
  vi.stubGlobal('fetch', vi.fn()
    .mockResolvedValueOnce(new Response('invalid json'))
    .mockResolvedValueOnce(Response.json({ detail: { reason: 'Unexpected shape' } }, { status: 503 })));
  await expect(listNotifications('session')).rejects.toThrow(invalidResponse);
  await expect(listNotifications('session')).rejects.toMatchObject({ status: 503, message: 'Request failed (503).' });
});

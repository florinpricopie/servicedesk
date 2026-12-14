import { createHmac } from 'node:crypto';
import { expect, test } from '@playwright/test';
import { TicketDtoSchema } from '../../../src/features/tickets/api/contracts/ticketDto.js';
import { TicketStatus } from '../../../src/shared/contracts/ticketStatus.js';
import { waitForApp } from '../../support/app.js';

// This is the deliberately fictional signing key in docker-compose.smoke.yml.
const smokeSigningKey = 'smoke-test-only-signing-key-at-least-32-bytes';

function withExpiry(token: string, offsetSeconds: number) {
  const [header, originalPayload] = token.split('.');
  const payload = JSON.parse(Buffer.from(originalPayload, 'base64url').toString('utf8')) as Record<string, unknown>;
  const expiresAtSeconds = Math.floor(Date.now() / 1000) + offsetSeconds;
  payload.exp = expiresAtSeconds;
  const body = `${header}.${Buffer.from(JSON.stringify(payload)).toString('base64url')}`;
  const signature = createHmac('sha256', smokeSigningKey).update(body).digest('base64url');
  return { token: `${body}.${signature}`, expiresAt: expiresAtSeconds * 1000 };
}

test('the server closes an authenticated WebSocket when its token expires', async ({ page, request }) => {
  await waitForApp(request);
  const login = await request.post('/api/auth/login', { data: { email: 'client@example.com', password: 'Client123!' } });
  expect(login.ok()).toBe(true);
  const session = await login.json() as { token: string };
  const shortSession = withExpiry(session.token, 10);
  await page.goto('/');

  const result = await page.evaluate(async ({ token }) => new Promise<{
    opened: boolean; handshake: boolean; invocation: boolean; closedAt: number;
  }>((resolve, reject) => {
    const url = new URL('/hubs/tickets', location.href);
    url.protocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
    url.searchParams.set('access_token', token);
    const socket = new WebSocket(url);
    let opened = false;
    let handshake = false;
    let invocation = false;
    const timer = window.setTimeout(() => {
      socket.close();
      reject(new Error('The authenticated WebSocket did not close after token expiry.'));
    }, 20_000);

    socket.onopen = () => {
      opened = true;
      socket.send('{"protocol":"json","version":1}\u001e');
    };
    socket.onmessage = (event: MessageEvent<string>) => {
      for (const part of event.data.split('\u001e').filter(Boolean)) {
        const frame = JSON.parse(part) as { type?: number; invocationId?: string; error?: string };
        if (!handshake && Object.keys(frame).length === 0) {
          handshake = true;
          socket.send(JSON.stringify({ type: 1, invocationId: 'before-expiry', target: 'LeaveTicket', arguments: [0] }) + '\u001e');
        } else if (frame.type === 3 && frame.invocationId === 'before-expiry' && !frame.error) {
          invocation = true;
        }
      }
    };
    socket.onclose = () => {
      window.clearTimeout(timer);
      resolve({ opened, handshake, invocation, closedAt: Date.now() });
    };
  }), { token: shortSession.token });

  expect(result.opened).toBe(true);
  expect(result.handshake).toBe(true);
  expect(result.invocation).toBe(true);
  expect(result.closedAt).toBeGreaterThanOrEqual(shortSession.expiresAt - 1000);
  expect(result.closedAt).toBeLessThan(shortSession.expiresAt + 10_000);
});

test('the hub rejects an expired token even during the HTTP clock-skew window', async ({ page, request }) => {
  await waitForApp(request);
  const login = await request.post('/api/auth/login', { data: { email: 'client@example.com', password: 'Client123!' } });
  expect(login.ok()).toBe(true);
  const session = await login.json() as { token: string };
  const expiredSession = withExpiry(session.token, -5);

  // The existing HTTP clock-skew policy stays unchanged.
  const me = await request.get('/api/auth/me', { headers: { Authorization: `Bearer ${expiredSession.token}` } });
  expect(me.status()).toBe(200);
  await page.goto('/');
  const result = await page.evaluate(async ({ token }) => new Promise<{ opened: boolean }>((resolve, reject) => {
    const url = new URL('/hubs/tickets', location.href);
    url.protocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
    url.searchParams.set('access_token', token);
    const socket = new WebSocket(url);
    let opened = false;
    const timer = window.setTimeout(() => {
      socket.close();
      reject(new Error('The expired-token WebSocket did not close.'));
    }, 10_000);
    socket.onopen = () => { opened = true; };
    socket.onclose = () => {
      window.clearTimeout(timer);
      resolve({ opened });
    };
  }), { token: expiredSession.token });
  expect(result.opened).toBe(false);
});

test('an agent cannot subscribe to an unassigned ticket conversation', async ({ page, request }) => {
  await waitForApp(request);
  const login = await request.post('/api/auth/login', { data: { email: 'agent@example.com', password: 'Agent123!' } });
  expect(login.ok()).toBe(true);
  const { token } = await login.json() as { token: string };
  const tickets = await request.get('/api/tickets', { headers: { Authorization: `Bearer ${token}` } });
  const open = TicketDtoSchema.array().parse(await tickets.json())
    .find((ticket) => ticket.status.id === TicketStatus.Open && ticket.assignedTo === null);
  expect(open).toBeDefined();
  await page.goto('/');

  const result = await page.evaluate(async ({ token, id }) => new Promise<string | undefined>((resolve, reject) => {
    const url = new URL('/hubs/tickets', location.href);
    url.protocol = location.protocol === 'https:' ? 'wss:' : 'ws:';
    url.searchParams.set('access_token', token);
    const socket = new WebSocket(url);
    const timer = window.setTimeout(() => {
      socket.close();
      reject(new Error('The hub did not answer the subscription request.'));
    }, 10_000);
    socket.onopen = () => { socket.send('{"protocol":"json","version":1}\u001e'); };
    socket.onmessage = ({ data }: MessageEvent<string>) => {
      for (const part of data.split('\u001e').filter(Boolean)) {
        const frame = JSON.parse(part) as { type?: number; invocationId?: string; error?: string };
        if (Object.keys(frame).length === 0) {
          socket.send(JSON.stringify({ type: 1, invocationId: 'unassigned', target: 'JoinTicket', arguments: [id] }) + '\u001e');
        } else if (frame.type === 3 && frame.invocationId === 'unassigned') {
          window.clearTimeout(timer);
          socket.close();
          resolve(frame.error);
        }
      }
    };
  }), { token, id: open!.id });
  expect(result).toContain('Ticket chat access denied.');
});

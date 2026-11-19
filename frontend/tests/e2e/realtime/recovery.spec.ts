import { deferred } from '../../support/async.js';
import { expect, test, type Page } from '@playwright/test';
import { waitForApp } from '../../support/app.js';

type MessageEvent = { id: number; ticketId: number; content: string };
type NotificationEvent = { id: number; ticketId: number; message: string };
type Frame = { type?: number; target?: string; invocationId?: string; arguments?: unknown[]; error?: string };
type SocketRecord = { closed: boolean; joined: number[]; left: number[]; messages: MessageEvent[]; notifications: NotificationEvent[] };


function observeHub(page: Page) {
  const records: SocketRecord[] = [];
  page.on('websocket', (socket) => {
    if (!socket.url().includes('/hubs/tickets')) return;
    const record: SocketRecord = { closed: false, joined: [], left: [], messages: [], notifications: [] };
    records.push(record);
    const invocations = new Map<string, { method: string; id: number }>();
    const frames = (payload: string | Buffer) => payload.toString().split('\u001e').filter(Boolean).map((part) => {
      try { return JSON.parse(part) as Frame; } catch { return {}; }
    });
    socket.on('framesent', ({ payload }) => {
      for (const frame of frames(payload)) {
        if ((frame.target === 'JoinTicket' || frame.target === 'LeaveTicket') && typeof frame.invocationId === 'string' && Array.isArray(frame.arguments) && typeof frame.arguments[0] === 'number') {
          invocations.set(frame.invocationId, { method: frame.target, id: frame.arguments[0] });
        }
      }
    });
    socket.on('framereceived', ({ payload }) => {
      for (const frame of frames(payload)) {
        if (frame.type === 3 && typeof frame.invocationId === 'string' && !frame.error) {
          const invocation = invocations.get(frame.invocationId);
          if (invocation?.method === 'JoinTicket') record.joined.push(invocation.id);
          if (invocation?.method === 'LeaveTicket') record.left.push(invocation.id);
        }
        if (frame.target === 'MessageCreated' && frame.arguments?.[0]) record.messages.push(frame.arguments[0] as MessageEvent);
        if (frame.target === 'NotificationCreated' && frame.arguments?.[0]) record.notifications.push(frame.arguments[0] as NotificationEvent);
      }
    });
    socket.on('close', () => { record.closed = true; });
  });
  return records;
}

async function signIn(page: Page, role: 'Client' | 'Agent', navigate = true) {
  if (navigate) await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  await page.getByRole('button', { name: new RegExp(`^${role} `) }).click();
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: role === 'Client' ? 'My requests' : 'All requests' })).toBeVisible();
  await expect(page.getByText('Loading requests...')).toHaveCount(0);
}

async function send(page: Page, message: string) {
  await page.getByLabel('Write a message').fill(message);
  await page.getByRole('button', { name: 'Send message' }).click();
  await expect(page.getByText(message)).toBeVisible();
}

test('reconnects, reconciles messages and notifications, and cleans up old sessions', async ({ page: client, browser, baseURL, request }) => {
  const agentContext = await browser.newContext({ baseURL });
  const agent = await agentContext.newPage();
  const records = observeHub(client);
  const snapshotReady = deferred();
  const releaseSnapshot = deferred();
  const markReady = deferred();
  const releaseMark = deferred();
  let delaySnapshot = false;

  // Keep the real WebSocket transport, but retain the browser socket so the
  // test can simulate an interrupted connection without a test-only app API.
  await client.addInitScript(() => {
    const NativeWebSocket = window.WebSocket;
    const sockets: WebSocket[] = [];
    class ObservedWebSocket extends NativeWebSocket {
      constructor(url: string | URL, protocols?: string | string[]) {
        super(url, protocols);
        if (new URL(url.toString(), location.href).pathname === '/hubs/tickets') sockets.push(this);
      }
    }
    window.WebSocket = ObservedWebSocket;
    (window as Window & { __testHubSockets?: WebSocket[] }).__testHubSockets = sockets;
  });

  try {
    await waitForApp(request);
    await signIn(client, 'Client');
    await signIn(agent, 'Agent');
    const ticketId = await client.evaluate(async () => {
      const token = localStorage.getItem('servicedesk_token');
      const response = await fetch('/api/tickets', { headers: { Authorization: `Bearer ${token}` } });
      const tickets = await response.json() as { id: number; title: string }[];
      const ticket = tickets.find((item) => item.title === 'Question about an invoice');
      if (!ticket) throw new Error('The seeded assigned ticket is missing.');
      return ticket.id;
    });
    await client.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await agent.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await expect(client.getByLabel('Write a message')).toBeVisible();
    await expect(agent.getByLabel('Write a message')).toBeVisible();
    await expect.poll(() => records.some((record) => record.joined.includes(ticketId)), { message: 'Client did not join the assigned ticket' }).toBe(true);
    const initial = [...records].reverse().find((record) => record.joined.includes(ticketId))!;

    await client.route('**/api/notifications', async (route) => {
      if (!delaySnapshot || route.request().method() !== 'GET') return route.continue();
      delaySnapshot = false;
      const response = await route.fetch();
      snapshotReady.resolve();
      await releaseSnapshot.promise;
      await route.fulfill({ response });
    });

    await client.context().setOffline(true);
    await client.evaluate(() => {
      const sockets = (window as Window & { __testHubSockets?: WebSocket[] }).__testHubSockets || [];
      const socket = [...sockets].reverse().find((item) => item.readyState === WebSocket.OPEN);
      if (socket) socket.close(4000, 'test reconnect');
    });
    await expect.poll(() => initial.closed, { message: 'The real SignalR WebSocket did not close' }).toBe(true);
    await send(agent, 'Message sent while the client was offline.');
    await expect(client.getByText('Message sent while the client was offline.')).toHaveCount(0);

    delaySnapshot = true;
    await client.context().setOffline(false);
    await snapshotReady.promise;
    await expect.poll(() => records.some((record) => record !== initial && record.joined.includes(ticketId)), { message: 'Client did not rejoin after reconnecting' }).toBe(true);
    const reconnected = [...records].reverse().find((record) => record !== initial && record.joined.includes(ticketId))!;
    await expect(client.getByText('Message sent while the client was offline.')).toHaveCount(1);

    // The notification snapshot is deliberately held after the server has
    // responded. A new live notification must survive when it is released.
    const previousNotifications = reconnected.notifications.length;
    await send(agent, 'Live message during the notification refresh.');
    await expect.poll(() => reconnected.notifications.length).toBeGreaterThan(previousNotifications);
    await expect(client.getByText('Live message during the notification refresh.')).toHaveCount(1);
    releaseSnapshot.resolve();
    await send(client, 'Client reply delivered once.');
    await expect(agent.getByText('Client reply delivered once.')).toHaveCount(1);
    await expect(client.getByText('Client reply delivered once.')).toHaveCount(1);

    // Leaving the conversation must remove its group subscription. The next
    // notification is a server-ordered barrier after the message broadcast.
    await client.getByRole('button', { name: 'All requests' }).click();
    await expect.poll(() => reconnected.left.includes(ticketId), { message: 'Client did not leave the previous ticket group' }).toBe(true);
    await client.getByRole('row').filter({ hasText: 'Cannot access my account' }).click();
    await expect(client.getByText('Conversation opens after assignment')).toBeVisible();
    const beforeThirdNotification = reconnected.notifications.length;
    await send(agent, 'Message after leaving the old ticket.');
    await expect.poll(() => reconnected.notifications.length).toBeGreaterThan(beforeThirdNotification);
    expect(reconnected.messages.filter((item) => item.content === 'Message after leaving the old ticket.')).toHaveLength(0);

    await client.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Notifications' }).click();
    const notificationRows = client.getByRole('button').filter({ hasText: 'You have a new message on your ticket.' });
    await expect(notificationRows).toHaveCount(3);

    // Hold markRead across logout and a new login with the same valid JWT.
    // The old completion must not reopen the previous ticket in the new session.
    const oldToken = await client.evaluate(() => localStorage.getItem('servicedesk_token'));
    expect(oldToken).toBeTruthy();
    await client.route('**/api/notifications/*/read', async (route) => {
      const response = await route.fetch();
      markReady.resolve();
      await releaseMark.promise;
      await route.fulfill({ response });
    });
    const markResponse = client.waitForResponse((response) => response.url().includes('/api/notifications/') && response.url().endsWith('/read'));
    await notificationRows.first().click();
    await markReady.promise;
    await client.getByRole('button', { name: 'Sign out' }).click();
    await expect(client.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await expect.poll(() => reconnected.closed, { message: 'SignalR connection remained open after logout' }).toBe(true);
    await client.route('**/api/auth/login', async (route) => {
      const response = await route.fetch();
      const body = await response.json() as { token: string; user: unknown };
      await route.fulfill({ response, json: { ...body, token: oldToken } });
    });
    await signIn(client, 'Client', false);
    expect(await client.evaluate(() => localStorage.getItem('servicedesk_token'))).toBe(oldToken);
    releaseMark.resolve();
    await (await markResponse).finished();
    await client.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(client.getByRole('heading', { name: 'My requests' })).toBeVisible();
    await expect(client.getByRole('heading', { name: 'Question about an invoice' })).toHaveCount(0);
  } finally {
    releaseSnapshot.resolve();
    releaseMark.resolve();
    await agentContext.close();
  }
});

test('a late join and message response cannot restore a previous conversation', async ({ page: client, browser, baseURL, request }) => {
  const agentContext = await browser.newContext({ baseURL });
  const agent = await agentContext.newPage();
  const records = observeHub(client);
  const messagesReady = deferred();
  const releaseMessages = deferred();
  await client.addInitScript(() => {
    const NativeWebSocket = window.WebSocket;
    const sockets: { release: () => void }[] = [];
    const control = window as Window & { __holdTicketJoin?: boolean; __heldTicketJoins?: number; __releaseTicketJoins?: () => void };
    control.__holdTicketJoin = false;
    control.__heldTicketJoins = 0;
    class ObservedWebSocket extends NativeWebSocket {
      private pending: (string | ArrayBufferLike | Blob | ArrayBufferView)[] = [];
      constructor(url: string | URL, protocols?: string | string[]) {
        super(url, protocols);
        if (new URL(url.toString(), location.href).pathname === '/hubs/tickets') sockets.push(this);
      }
      send(data: string | ArrayBufferLike | Blob | ArrayBufferView) {
        if (control.__holdTicketJoin && typeof data === 'string' && data.includes('"target":"JoinTicket"')) {
          this.pending.push(data);
          control.__heldTicketJoins = (control.__heldTicketJoins || 0) + 1;
          return;
        }
        super.send(data);
      }
      release() {
        for (const data of this.pending.splice(0)) super.send(data);
      }
    }
    control.__releaseTicketJoins = () => { control.__holdTicketJoin = false; sockets.forEach((socket) => socket.release()); };
    window.WebSocket = ObservedWebSocket;
  });

  try {
    await waitForApp(request);
    await signIn(agent, 'Agent');
    await agent.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await expect(agent.getByLabel('Write a message')).toBeVisible();
    await send(agent, 'A delayed message from the previous conversation.');

    await signIn(client, 'Client');
    const ticketId = await client.evaluate(async () => {
      const token = localStorage.getItem('servicedesk_token');
      const response = await fetch('/api/tickets', { headers: { Authorization: `Bearer ${token}` } });
      const tickets = await response.json() as { id: number; title: string }[];
      const ticket = tickets.find((item) => item.title === 'Question about an invoice');
      if (!ticket) throw new Error('The seeded assigned ticket is missing.');
      return ticket.id;
    });
    await client.route(`**/api/tickets/${ticketId}/messages`, async (route) => {
      if (route.request().method() !== 'GET') return route.continue();
      const response = await route.fetch();
      messagesReady.resolve();
      await releaseMessages.promise;
      await route.fulfill({ response });
    });
    await client.evaluate(() => { (window as Window & { __holdTicketJoin?: boolean }).__holdTicketJoin = true; });
    const delayedResponse = client.waitForResponse((response) => response.url().endsWith(`/api/tickets/${ticketId}/messages`) && response.request().method() === 'GET');
    await client.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await messagesReady.promise;
    await expect.poll(() => client.evaluate(() => (window as Window & { __heldTicketJoins?: number }).__heldTicketJoins || 0), { message: 'JoinTicket was not held by the test transport' }).toBeGreaterThan(0);
    await client.getByRole('button', { name: 'All requests' }).click();
    await client.getByRole('row').filter({ hasText: 'Cannot access my account' }).click();
    await expect(client.getByRole('heading', { name: 'Cannot access my account' })).toBeVisible();
    await client.evaluate(() => (window as Window & { __releaseTicketJoins?: () => void }).__releaseTicketJoins?.());
    await expect.poll(() => records.some((record) => record.joined.includes(ticketId) && record.left.includes(ticketId)), { message: 'The late join was not followed by a leave' }).toBe(true);
    releaseMessages.resolve();
    await (await delayedResponse).finished();
    await client.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(client.getByText('A delayed message from the previous conversation.')).toHaveCount(0);
    await expect(client.getByText('Conversation opens after assignment')).toBeVisible();
  } finally {
    releaseMessages.resolve();
    await agentContext.close();
  }
});

import { deferred } from '../../support/async.js';
import { expect, test, type Page } from '@playwright/test';
import { waitForApp } from '../../support/app.js';
import { signIn } from '../../support/signIn.js';
import { captureHubSocket, observeHub, reconnect } from '../../support/hub.js';

async function send(page: Page, message: string) {
  await page.getByLabel('Write a message').fill(message);
  await page.getByRole('button', { name: 'Send message' }).click();
  await expect(page.getByText(message)).toBeVisible();
}

test('reconnects, reconciles messages and notifications, and cleans up old sessions', async ({ page: client, browser, baseURL, request }) => {
  const agentContext = await browser.newContext({ baseURL });
  const agent = await agentContext.newPage();
  const { records } = observeHub(client);
  const snapshotReady = deferred();
  const releaseSnapshot = deferred();
  const markReady = deferred();
  const releaseMark = deferred();
  let delaySnapshot = false;

  await captureHubSocket(client);

  try {
    await waitForApp(request);
    await signIn(client, 'Client', { scenario: 'reconnect' });
    await signIn(agent, 'Agent', { scenario: 'reconnect' });
    await client.getByRole('row').filter({ hasText: 'reconnect conversation' }).click();
    await agent.getByRole('row').filter({ hasText: 'reconnect conversation' }).click();
    await expect(client.getByLabel('Write a message')).toBeVisible();
    await expect(agent.getByLabel('Write a message')).toBeVisible();
    const ticketId = Number(new URL(agent.url()).pathname.split('/').pop());
    expect(ticketId).toBeGreaterThan(0);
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

    await reconnect(client, async () => {
      await expect.poll(() => initial.closed).toBe(true);
      await send(agent, 'Message sent while the client was offline.');
      await expect(client.getByText('Message sent while the client was offline.')).toHaveCount(0);
      delaySnapshot = true;
    });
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
    await client.getByRole('row').filter({ hasText: 'reconnect unassigned' }).click();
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
    await signIn(client, 'Client', { scenario: 'reconnect', path: null });
    expect(await client.evaluate(() => localStorage.getItem('servicedesk_token'))).toBe(oldToken);
    releaseMark.resolve();
    await (await markResponse).finished();
    await client.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(client.getByRole('heading', { name: 'My requests' })).toBeVisible();
    await expect(client.getByRole('heading', { name: 'reconnect conversation' })).toHaveCount(0);
  } finally {
    releaseSnapshot.resolve();
    releaseMark.resolve();
    await agentContext.close();
  }
});

test('a late join and message response cannot restore a previous conversation', async ({ page: client, browser, baseURL, request }) => {
  const agentContext = await browser.newContext({ baseURL });
  const agent = await agentContext.newPage();
  const { records } = observeHub(client);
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
    await signIn(agent, 'Agent', { scenario: 'latejoin' });
    await agent.getByRole('row').filter({ hasText: 'latejoin conversation' }).click();
    await expect(agent.getByLabel('Write a message')).toBeVisible();
    await send(agent, 'A delayed message from the previous conversation.');

    await signIn(client, 'Client', { scenario: 'latejoin' });
    const ticketId = Number(new URL(agent.url()).pathname.split('/').pop());
    expect(ticketId).toBeGreaterThan(0);
    await client.route(`**/api/tickets/${ticketId}/messages`, async (route) => {
      if (route.request().method() !== 'GET') return route.continue();
      const response = await route.fetch();
      messagesReady.resolve();
      await releaseMessages.promise;
      await route.fulfill({ response });
    });
    await client.evaluate(() => { (window as Window & { __holdTicketJoin?: boolean }).__holdTicketJoin = true; });
    const delayedResponse = client.waitForResponse((response) => response.url().endsWith(`/api/tickets/${ticketId}/messages`) && response.request().method() === 'GET');
    await client.getByRole('row').filter({ hasText: 'latejoin conversation' }).click();
    await messagesReady.promise;
    await expect.poll(() => client.evaluate(() => (window as Window & { __heldTicketJoins?: number }).__heldTicketJoins || 0), { message: 'JoinTicket was not held by the test transport' }).toBeGreaterThan(0);
    await client.getByRole('button', { name: 'All requests' }).click();
    await client.getByRole('row').filter({ hasText: 'latejoin unassigned' }).click();
    await expect(client.getByRole('heading', { name: 'latejoin unassigned' })).toBeVisible();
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

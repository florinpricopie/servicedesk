import { TicketStatus } from '../../../src/shared/contracts/ticketStatus.js';
import { deferred } from '../../support/async.js';
import { expect, test, type Page } from '@playwright/test';
import { waitForApp } from '../../support/app.js';

// Observe successful SignalR group joins, so a fast sender cannot beat the
// other session's subscription and make the live-message assertion flaky.
function watchJoinedTickets(page: Page) {
  const joined = new Map<number, number>();
  const events: { target: string; value: unknown }[] = [];
  page.on('websocket', (socket) => {
    if (!socket.url().includes('/hubs/tickets')) return;
    const invocations = new Map<string, number>();
    const frames = (payload: string | Buffer) => payload.toString().split('\u001e').filter(Boolean).map((part) => {
      try { return JSON.parse(part) as Record<string, unknown>; } catch { return {}; }
    });
    socket.on('framesent', ({ payload }) => {
      for (const frame of frames(payload)) {
        if (frame.target === 'JoinTicket' && typeof frame.invocationId === 'string' && Array.isArray(frame.arguments) && typeof frame.arguments[0] === 'number') {
          invocations.set(frame.invocationId, frame.arguments[0]);
        }
      }
    });
    socket.on('framereceived', ({ payload }) => {
      for (const frame of frames(payload)) {
        if (frame.type === 3 && typeof frame.invocationId === 'string' && !frame.error) {
          const id = invocations.get(frame.invocationId);
          if (id !== undefined) joined.set(id, (joined.get(id) || 0) + 1);
        }
        if ((frame.target === 'TicketUpdated' || frame.target === 'TicketRemoved') && Array.isArray(frame.arguments)) events.push({ target: frame.target, value: frame.arguments[0] });
      }
    });
  });
  return {
    wait: async (ticketId: number, count = 1) => {
      await expect.poll(() => joined.get(ticketId) || 0, { message: `SignalR did not join ticket ${ticketId}` }).toBeGreaterThanOrEqual(count);
    },
    count: (ticketId: number) => joined.get(ticketId) || 0,
    events,
  };
}


async function captureHubSockets(page: Page) {
  let closed = 0;
  page.on('websocket', (socket) => { if (socket.url().includes('/hubs/tickets')) socket.on('close', () => { closed++; }); });
  await page.addInitScript(() => {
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
  return () => closed;
}

async function reconnect(page: Page, closedCount: () => number) {
  const before = closedCount();
  await page.context().setOffline(true);
  await page.evaluate(() => {
    const sockets = (window as Window & { __testHubSockets?: WebSocket[] }).__testHubSockets || [];
    const socket = [...sockets].reverse().find((item) => item.readyState === WebSocket.OPEN);
    if (socket) socket.close(4000, 'test reconnect');
  });
  await expect.poll(closedCount, { message: 'The real SignalR connection did not close' }).toBeGreaterThan(before);
  await page.context().setOffline(false);
}

async function holdNextTicketSnapshot(page: Page) {
  const ready = deferred();
  const release = deferred();
  const done = deferred();
  let hold = true;
  await page.route('**/api/tickets', async (route) => {
    if (!hold || route.request().method() !== 'GET') return route.continue();
    hold = false;
    const response = await route.fetch();
    ready.resolve();
    await release.promise;
    await route.fulfill({ response });
    done.resolve();
  });
  return { ready, release, done };
}

async function signIn(page: Page, role: 'Client' | 'Agent') {
  await page.goto('/');
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  await page.getByRole('button', { name: new RegExp(`^${role} `) }).click();
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: role === 'Client' ? 'My requests' : 'All requests' })).toBeVisible();
  await expect(page.getByText('Loading requests...')).toHaveCount(0);
}

test('shows authentication and API errors', async ({ page, request }) => {
  await waitForApp(request);
  await page.goto('/');
  await page.getByLabel('Password', { exact: true }).fill('incorrect-password');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toHaveText('Incorrect email address or password.');

  await signIn(page, 'Client');
  await page.getByRole('button', { name: 'New request' }).click();
  const dialog = page.getByRole('dialog', { name: 'New support request' });
  await dialog.getByLabel('Subject').fill('Request with an API error');
  await dialog.getByLabel('Description').fill('No real ticket is created by this test.');
  await page.route('**/api/tickets', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ status: 409, json: { message: 'You have no support credits remaining.' } });
    } else {
      await route.continue();
    }
  });
  await dialog.getByRole('button', { name: 'Create request' }).click();
  await expect(dialog.getByRole('alert')).toHaveText('You have no support credits remaining.');
});

test('client and agent complete a support request with live chat', async ({ page: client, browser, baseURL, request }) => {
  const agentContext = await browser.newContext({ baseURL });
  const agent = await agentContext.newPage();
  const clientJoined = watchJoinedTickets(client);
  const agentJoined = watchJoinedTickets(agent);
  const title = `Smoke request ${Date.now()}`;
  const description = 'A fictional request created by the isolated smoke test.';
  const clientMessage = 'Hello, I need a hand with this request.';
  const agentMessage = 'I can help with that.';
  let clientSnapshot: Awaited<ReturnType<typeof holdNextTicketSnapshot>> | undefined;
  let agentSnapshot: Awaited<ReturnType<typeof holdNextTicketSnapshot>> | undefined;

  try {
    const clientClosed = await captureHubSockets(client);
    const agentClosed = await captureHubSockets(agent);
    await waitForApp(request);
    await signIn(client, 'Client');
    await expect(client.getByText('3 support credits available')).toBeVisible();
    clientSnapshot = await holdNextTicketSnapshot(client);
    await reconnect(client, clientClosed);
    await clientSnapshot.ready.promise;
    await client.getByRole('button', { name: 'New request' }).click();
    const dialog = client.getByRole('dialog', { name: 'New support request' });
    await dialog.getByLabel('Subject').fill(title);
    await dialog.getByLabel('Description').fill(description);
    await dialog.getByLabel('Category').selectOption('Technical');
    await dialog.getByLabel('Priority').selectOption('High');
    const createdResponse = client.waitForResponse((response) => response.url().endsWith('/api/tickets') && response.request().method() === 'POST');
    await dialog.getByRole('button', { name: 'Create request' }).click();
    const response = await createdResponse;
    expect(response.status()).toBe(201);
    const created = await response.json() as { id: number };
    expect(created.id).toBeGreaterThan(0);
    await expect(client.getByRole('heading', { name: title })).toBeVisible();
    await expect(client.getByText(description)).toBeVisible();
    await expect(client.getByText('Conversation opens after assignment')).toBeVisible();
    // A stale list fetched before creation must not erase the local creation.
    clientSnapshot.release.resolve();
    await clientSnapshot.done.promise;
    await client.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));

    // Exercise the list and open the created ticket again before the agent acts.
    await client.getByRole('button', { name: 'All requests' }).click();
    await expect(client.getByText('2 support credits available')).toBeVisible();
    const row = client.getByRole('row').filter({ hasText: title });
    await expect(row).toBeVisible();
    await row.click();
    await expect(client.getByRole('heading', { name: title })).toBeVisible();

    await signIn(agent, 'Agent');
    agentSnapshot = await holdNextTicketSnapshot(agent);
    await reconnect(agent, agentClosed);
    await agentSnapshot.ready.promise;
    const agentRow = agent.getByRole('row').filter({ hasText: title });
    await expect(agentRow).toBeVisible();
    await agentRow.click();
    await expect(agent.getByRole('heading', { name: title })).toBeVisible();
    await agent.getByRole('button', { name: 'Take request' }).click();
    await expect(agent.getByRole('button', { name: 'Mark resolved' })).toBeVisible();
    await expect(client.getByLabel('Write a message')).toBeVisible();
    await expect(agent.getByLabel('Write a message')).toBeVisible();
    await expect.poll(() => {
      const removed = agentJoined.events.findIndex((event) => event.target === 'TicketRemoved' && event.value === created.id);
      const updated = agentJoined.events.findIndex((event) => event.target === 'TicketUpdated' && (event.value as { id?: number; statusId?: number })?.id === created.id && (event.value as { statusId?: number })?.statusId === TicketStatus.InProgress);
      return removed >= 0 && updated > removed;
    }, { message: 'Agent did not receive TicketRemoved followed by TicketUpdated' }).toBe(true);
    await Promise.all([clientJoined.wait(created.id), agentJoined.wait(created.id)]);
    const agentJoins = agentJoined.count(created.id);
    // The delayed pre-claim list must replay remove then update for the winner.
    agentSnapshot.release.resolve();
    await agentSnapshot.done.promise;
    await agent.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await agent.getByRole('button', { name: 'All requests' }).click();
    await expect(agentRow).toContainText('In progress');
    await agentRow.click();
    await expect(agent.getByRole('button', { name: 'Mark resolved' })).toBeVisible();
    await agentJoined.wait(created.id, agentJoins + 1);

    // Neither page reloads: the opposite browser must receive each live message.
    await client.getByLabel('Write a message').fill(clientMessage);
    await client.getByRole('button', { name: 'Send message' }).click();
    await expect(agent.getByText(clientMessage)).toBeVisible();
    await agent.getByLabel('Write a message').fill(agentMessage);
    await agent.getByRole('button', { name: 'Send message' }).click();
    await expect(client.getByText(agentMessage)).toBeVisible();
    await expect(client.getByText(clientMessage)).toHaveCount(1);
    await expect(agent.getByText(agentMessage)).toHaveCount(1);

    const numericResolution = agent.waitForRequest(request => request.method() === 'PATCH' && request.url().endsWith('/status'));
    await agent.getByRole('button', { name: 'Mark resolved' }).click();
    expect((await numericResolution).postDataJSON()).toEqual({ statusId: TicketStatus.Resolved });
    await expect(agent.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
    await expect(client.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
    await client.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Notifications' }).click();
    await expect(client.getByText('Your ticket has been resolved.')).toBeVisible();
  } finally {
    clientSnapshot?.release.resolve();
    agentSnapshot?.release.resolve();
    await agentContext.close();
  }
});

import { expect, test, type Request } from '@playwright/test';
import { waitForApp } from '../../../support/app.js';

const tokenKey = 'servicedesk_token';
const demoNames = { Client: 'Alex Morgan', Agent: 'Taylor Reed' };

for (const role of ['Client', 'Agent'] as const) {
  test(`${role} can restore a session and sign out`, async ({ page, request }) => {
    await waitForApp(request);
    await page.goto('/');
    await page.getByRole('button', { name: new RegExp(`^${role} `) }).click();
    const initialMe = page.waitForResponse((response) => response.url().endsWith('/api/auth/me'));
    await page.getByRole('button', { name: 'Sign in' }).click();
    expect((await initialMe).status()).toBe(200);
    await expect(page.getByRole('banner').getByText(demoNames[role], { exact: true })).toBeVisible();

    const token = await page.evaluate((key) => localStorage.getItem(key), tokenKey);
    expect(token).toBeTruthy();
    const restoredMe = page.waitForResponse((response) => response.url().endsWith('/api/auth/me'));
    await page.reload();
    expect((await restoredMe).status()).toBe(200);
    await expect(page.getByRole('banner').getByText(demoNames[role], { exact: true })).toBeVisible();
    expect(await page.evaluate((key) => localStorage.getItem(key), tokenKey)).toBe(token);

    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    expect(await page.evaluate((key) => localStorage.getItem(key), tokenKey)).toBeNull();
    await page.reload();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await expect(page.getByRole('banner').getByText(demoNames[role], { exact: true })).toHaveCount(0);
  });
}

test('an expired session clears the workspace and closes its realtime connection', async ({ page, request }) => {
  await waitForApp(request);
  await page.clock.install({ time: new Date() });
  const sockets: { connected: boolean; closed: boolean }[] = [];
  page.on('websocket', (socket) => {
    if (new URL(socket.url()).pathname !== '/hubs/tickets') return;
    const state = { connected: false, closed: false };
    sockets.push(state);
    socket.on('framereceived', ({ payload }) => {
      if (typeof payload === 'string' && payload.split('\u001e').includes('{}')) state.connected = true;
    });
    socket.on('close', () => { state.closed = true; });
  });

  await page.goto('/');
  await page.getByRole('button', { name: /^Client / }).click();
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
  await expect.poll(() => sockets.some((socket) => socket.connected), { message: 'The SignalR WebSocket did not connect' }).toBe(true);

  const millisecondsUntilExpiry = await page.evaluate((key) => {
    const token = localStorage.getItem(key);
    if (!token) throw new Error('The test session was not saved.');
    const base64 = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const payload = JSON.parse(atob(base64.padEnd(Math.ceil(base64.length / 4) * 4, '='))) as { exp: number };
    return payload.exp * 1000 - Date.now();
  }, tokenKey);
  expect(millisecondsUntilExpiry).toBeGreaterThan(0);

  await page.clock.fastForward(millisecondsUntilExpiry + 1000);
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  expect(await page.evaluate((key) => localStorage.getItem(key), tokenKey)).toBeNull();
  await expect.poll(() => sockets.every((socket) => socket.closed), { message: 'The expired session left a WebSocket open' }).toBe(true);
  const openedBeforeWaiting = sockets.length;
  await page.clock.fastForward(60_000);
  expect(sockets).toHaveLength(openedBeforeWaiting);
});

test('an invalid stored session is rejected and removed', async ({ page, request }) => {
  await waitForApp(request);
  await page.goto('/');
  await page.evaluate((key) => localStorage.setItem(key, 'invalid-demo-token'), tokenKey);
  const rejectedMe = page.waitForResponse((response) => response.url().endsWith('/api/auth/me'));
  await page.reload();
  expect((await rejectedMe).status()).toBe(401);
  await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
  expect(await page.evaluate((key) => localStorage.getItem(key), tokenKey)).toBeNull();
});

test('old workspace snapshots cannot overwrite a new session using the same JWT', async ({ page, request }) => {
  await waitForApp(request);
  let release!: () => void;
  const released = new Promise<void>((resolve) => { release = resolve; });
  const captured = new Set<string>();
  const held = new Set<string>();
  const paths = ['/api/tickets', '/api/notifications', '/api/billing/status'];
  let oldBalanceRequest: Request | undefined;
  let oldBalanceCancelled = false;
  page.on('requestfailed', (outgoing) => {
    if (outgoing === oldBalanceRequest) oldBalanceCancelled = true;
  });

  for (const path of paths) {
    await page.route(`**${path}`, async (route) => {
      if (route.request().method() !== 'GET' || captured.has(path)) return route.continue();
      captured.add(path);
      if (path === '/api/billing/status') oldBalanceRequest = route.request();
      const response = await route.fetch();
      held.add(path);
      // Distinguish stale data without changing the shared demo database.
      const body: unknown = await response.json();
      await released;
      if (path === '/api/tickets') {
        const tickets = body as { title: string }[];
        await route.fulfill({ response, json: tickets.map((ticket) => ({ ...ticket, title: 'Previous session snapshot' })) });
      } else if (path === '/api/billing/status') {
        await route.fulfill({ response, json: { ...body as object, credits: 999 } }).catch(() => {});
      } else {
        await route.fulfill({ response });
      }
    });
  }

  try {
    await page.goto('/');
    await page.getByRole('button', { name: /^Client / }).click();
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
    await expect.poll(() => held.size).toBe(paths.length);
    const token = await page.evaluate((key) => localStorage.getItem(key), tokenKey);
    expect(token).toBeTruthy();

    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await expect.poll(() => oldBalanceCancelled).toBe(true);
    // Reuse the exact JWT so token comparison alone cannot reject old snapshots.
    await page.route('**/api/auth/login', async (route) => {
      const response = await route.fetch();
      const body = await response.json() as { token: string; user: unknown };
      await route.fulfill({ response, json: { ...body, token } });
    });
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('row').filter({ hasText: 'Question about an invoice' })).toBeVisible();
    await expect(page.getByText('3 support credits available')).toBeVisible();
    expect(await page.evaluate((key) => localStorage.getItem(key), tokenKey)).toBe(token);

    const completed = paths.filter((path) => path !== '/api/billing/status').map((path) => page.waitForResponse((response) => new URL(response.url()).pathname === path)
      .then((response) => response.finished()));
    release();
    await Promise.all(completed);
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page.getByRole('row').filter({ hasText: 'Question about an invoice' })).toBeVisible();
    await expect(page.getByText('3 support credits available')).toBeVisible();
    await expect(page.getByText('Previous session snapshot')).toHaveCount(0);
    await expect(page.getByText('999 support credits available')).toHaveCount(0);
  } finally {
    release();
  }
});

for (const [firstRole, nextRole] of [['Client', 'Agent'], ['Agent', 'Client']] as const) {
  test(`signing out clears ${firstRole} state before signing in as ${nextRole}`, async ({ page, request }) => {
    await waitForApp(request);
    await page.goto('/');
    await page.getByRole('button', { name: new RegExp(`^${firstRole} `) }).click();
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('banner').getByText(demoNames[firstRole], { exact: true })).toBeVisible();
    await page.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await expect(page.getByRole('heading', { name: 'Question about an invoice' })).toBeVisible();

    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    expect(await page.evaluate((key) => localStorage.getItem(key), tokenKey)).toBeNull();
    await page.getByRole('button', { name: new RegExp(`^${nextRole} `) }).click();
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('banner').getByText(demoNames[nextRole], { exact: true })).toBeVisible();
    await expect(page.getByRole('heading', { name: nextRole === 'Client' ? 'My requests' : 'All requests' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Question about an invoice' })).toHaveCount(0);
    if (nextRole === 'Agent') {
      await expect(page.getByText(/support credits available/)).toHaveCount(0);
      await expect(page.getByRole('button', { name: 'New request' })).toHaveCount(0);
    } else {
      await expect(page.getByText('3 support credits available')).toBeVisible();
      await expect(page.getByRole('button', { name: 'New request' })).toBeVisible();
    }
  });
}

test('workspace startup does not duplicate pending loads when mount effects replay', async ({ page, request }) => {
  await waitForApp(request);
  let release!: () => void;
  const released = new Promise<void>((resolve) => { release = resolve; });
  let lists = 0;
  page.on('request', (outgoing) => {
    if (new URL(outgoing.url()).pathname === '/api/tickets' && outgoing.method() === 'GET') lists++;
  });
  await page.route('**/api/auth/me', async (route) => {
    const response = await route.fetch();
    await released;
    await route.fulfill({ response });
  });
  try {
    await page.goto('/');
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('row').filter({ hasText: 'Question about an invoice' })).toBeVisible();
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    expect(lists).toBe(1);
    const me = page.waitForResponse('**/api/auth/me');
    release();
    await (await me).finished();
    // The confirmed account still triggers the existing fresh workspace load.
    await expect.poll(() => lists).toBe(2);
  } finally {
    release();
  }
});

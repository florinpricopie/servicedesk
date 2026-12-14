import { TicketStatus, ticketStatusDescriptors } from '../../../../src/shared/contracts/ticketStatus.js';
import { gate } from '../../../support/async.js';
import { expect, test, type Page } from '@playwright/test';
import { TicketDtoSchema } from '../../../../src/features/tickets/api/contracts/ticketDto.js';
import type { Ticket } from '../../../../src/features/tickets/types.js';
import { signIn } from '../../../support/signIn.js';
import { waitForApp } from '../../../support/app.js';
import { ticketPayload } from '../../../support/tickets.js';

async function observeTicketHub(page: Page) {
  await page.addInitScript(() => {
    const NativeWebSocket = window.WebSocket;
    const control = window as Window & { __ticketHubReady?: boolean; __ticketEvent?: (target: string, value: unknown) => void };
    class ObservedWebSocket extends NativeWebSocket {
      constructor(url: string | URL, protocols?: string | string[]) {
        super(url, protocols);
        if (new URL(url.toString(), location.href).pathname !== '/hubs/tickets') return;
        this.addEventListener('message', ({ data }) => {
          if (typeof data === 'string' && data.split('\u001e').includes('{}')) control.__ticketHubReady = true;
        });
        // Deliver deterministic server-shaped events without mutating demo data.
        control.__ticketEvent = (target, value) => this.dispatchEvent(new MessageEvent('message', {
          data: JSON.stringify({ type: 1, target, arguments: [value] }) + '\u001e',
        }));
      }
    }
    window.WebSocket = ObservedWebSocket;
  });
}

test('live updates survive a delayed detail, and removal closes the selected ticket', async ({ page, request }) => {
  await waitForApp(request);
  await observeTicketHub(page);
  const detail = gate();
  let snapshot: Ticket | null = null;
  await page.route(/\/api\/tickets\/\d+$/, async (route) => {
    const response = await route.fetch();
    snapshot = TicketDtoSchema.parse(await response.json());
    await detail.promise;
    await route.fulfill({ response });
  });
  try {
    await signIn(page, 'Client');
    await expect.poll(() => page.evaluate(() => (window as Window & { __ticketHubReady?: boolean }).__ticketHubReady)).toBe(true);
    await page.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await expect.poll(() => snapshot !== null).toBe(true);
    const updated: Ticket = { ...snapshot!, title: 'Invoice updated while detail was loading', status: ticketStatusDescriptors[TicketStatus.Resolved] };
    await page.evaluate((value) => (window as Window & { __ticketEvent?: (target: string, value: unknown) => void }).__ticketEvent?.('TicketUpdated', value), ticketPayload(updated));
    const response = page.waitForResponse(/\/api\/tickets\/\d+$/);
    detail.release();
    await (await response).finished();
    await expect(page.getByRole('heading', { name: updated.title })).toBeVisible();
    await expect(page.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
    await page.getByRole('button', { name: 'All requests' }).click();
    await expect(page.getByRole('row').filter({ hasText: updated.title })).toContainText('Resolved');

    // Open the same ticket again with a server snapshot matching the live update.
    await page.unroute(/\/api\/tickets\/\d+$/);
    await page.route(`**/api/tickets/${updated.id}`, (route) => route.fulfill({ json: ticketPayload(updated) }));
    await page.getByRole('row').filter({ hasText: updated.title }).click();
    await expect(page.getByRole('heading', { name: updated.title })).toBeVisible();
    await page.route('**/api/tickets', async (route) => {
      const response = await route.fetch();
      const items = TicketDtoSchema.array().parse(await response.json());
      await route.fulfill({ response, json: items.filter((item) => item.id !== updated.id).map(ticketPayload) });
    });
    await page.evaluate((id) => (window as Window & { __ticketEvent?: (target: string, value: unknown) => void }).__ticketEvent?.('TicketRemoved', id), updated.id);
    await expect(page).toHaveURL(/\/requests$/);
    await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
    await expect(page.getByRole('alert')).toContainText('This request has been picked up by another agent.');
    await expect(page.getByRole('row').filter({ hasText: /Question about an invoice|Invoice updated while detail was loading/ })).toHaveCount(0);
  } finally {
    detail.release();
  }
});

test('a delayed detail response cannot replace a later selection', async ({ page, request }) => {
  await waitForApp(request);
  const detail = gate();
  let ready = false;
  let held = false;
  await page.route(/\/api\/tickets\/\d+$/, async (route) => {
    if (held) return route.continue();
    held = true;
    const response = await route.fetch();
    ready = true;
    await detail.promise;
    await route.fulfill({ response });
  });
  try {
    await signIn(page, 'Client');
    await page.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
    await expect.poll(() => ready).toBe(true);
    await page.getByRole('button', { name: 'All requests' }).click();
    await page.getByRole('row').filter({ hasText: 'Cannot access my account' }).click();
    await expect(page.getByRole('heading', { name: 'Cannot access my account' })).toBeVisible();
    const response = page.waitForResponse(/\/api\/tickets\/\d+$/);
    detail.release();
    await (await response).finished();
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page.getByRole('heading', { name: 'Cannot access my account' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Question about an invoice' })).toHaveCount(0);
  } finally {
    detail.release();
  }
});

for (const olderBackground of [true, false]) {
  for (const olderFails of [false, true]) {
    test(`a newer refresh protects list and detail from an older ${olderBackground ? 'background' : 'foreground'} ${olderFails ? 'failure' : 'snapshot'}`, async ({ page, request }) => {
      await waitForApp(request);
      await observeTicketHub(page);
      const me = gate();
      const older = gate();
      const newer = gate();
      let lists = 0;
      await page.route('**/api/auth/me', async (route) => {
        const response = await route.fetch();
        await me.promise;
        await route.fulfill({ response });
      });
      await page.route('**/api/tickets', async (route) => {
        const index = ++lists;
        const response = await route.fetch();
        const items = TicketDtoSchema.array().parse(await response.json());
        if (index === 2) {
          await older.promise;
          if (olderFails) return route.fulfill({ status: 503, json: { message: 'Obsolete refresh failed' } });
        }
        if (index === 3) {
          await newer.promise;
          return route.fulfill({ response, json: items.map((item) => item.title === 'Question about an invoice' ? { ...item, status: ticketStatusDescriptors[TicketStatus.Resolved] } : item).map(ticketPayload) });
        }
        await route.fulfill({ response });
      });
      try {
        await signIn(page, 'Client');
        await expect.poll(() => page.evaluate(() => (window as Window & { __ticketHubReady?: boolean }).__ticketHubReady)).toBe(true);
        await page.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
        await expect(page.getByLabel('Write a message')).toBeVisible();
        // Exercise both foreground/background orders without a live status update.
        const startBackground = () => page.evaluate(() => (window as Window & { __ticketEvent?: (target: string, value: unknown) => void }).__ticketEvent?.('TicketRemoved', 999999));
        if (olderBackground) await startBackground();
        else me.release();
        await expect.poll(() => lists).toBe(2);
        if (olderBackground) me.release();
        else await startBackground();
        await expect.poll(() => lists).toBe(3);
        const newerResponse = page.waitForResponse('**/api/tickets');
        newer.release();
        await (await newerResponse).finished();
        await expect(page.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
        const olderResponse = page.waitForResponse('**/api/tickets');
        older.release();
        await (await olderResponse).finished();
        await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
        await expect(page.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
        await expect(page.getByRole('alert')).toHaveCount(0);
        await page.getByRole('button', { name: 'All requests' }).click();
        await expect(page.getByText('Loading requests...')).toHaveCount(0);
        await expect(page.getByRole('row').filter({ hasText: 'Question about an invoice' })).toContainText('Resolved');
      } finally {
        me.release();
        older.release();
        newer.release();
      }
    });
  }
}

test('a failed removal check keeps the ticket open until a manual retry confirms removal', async ({ page, request }) => {
  await waitForApp(request);
  await observeTicketHub(page);
  await signIn(page, 'Agent');
  await expect.poll(() => page.evaluate(() => (window as Window & { __ticketHubReady?: boolean }).__ticketHubReady)).toBe(true);
  const title = 'Cannot access my account';
  await page.getByRole('row').filter({ hasText: title }).click();
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
  const id = Number(new URL(page.url()).pathname.split('/').pop());
  let reads = 0;
  await page.route('**/api/tickets', async route => {
    reads++;
    if (reads <= 3) return route.fulfill({ status: 503, json: { message: 'Unavailable' } });
    const response = await route.fetch();
    const items = TicketDtoSchema.array().parse(await response.json());
    await route.fulfill({ response, json: items.filter(item => item.id !== id).map(ticketPayload) });
  });
  await page.evaluate(id => (window as Window & { __ticketEvent?: (target: string, value: unknown) => void })
    .__ticketEvent?.('TicketRemoved', id), id);
  await expect(page.getByRole('alert')).toContainText('Requests may be out of date.');
  expect(reads).toBe(3);
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
  await page.getByRole('button', { name: 'Retry syncing requests' }).click();
  await expect(page).toHaveURL(/\/requests$/);
  await expect(page.getByRole('alert')).toContainText('picked up by another agent');
  await expect(page.getByText('Requests may be out of date.')).toHaveCount(0);
  await expect(page.getByRole('row').filter({ hasText: title })).toHaveCount(0);
  expect(reads).toBe(4);
});

test('a live claim changes the action without marking resolution busy during the pending claim', async ({ page, request }) => {
  await waitForApp(request);
  await observeTicketHub(page);
  const queue = page.waitForResponse('**/api/tickets');
  await signIn(page, 'Agent');
  const initial = TicketDtoSchema.array().parse(await (await queue).json());
  const assignedTo = initial.find(item => item.assignedTo !== null)?.assignedTo;
  if (!assignedTo) throw new Error('Expected an assigned request in the demo agent queue.');
  await expect.poll(() => page.evaluate(() => (window as Window & { __ticketHubReady?: boolean }).__ticketHubReady)).toBe(true);
  const detail = page.waitForResponse(/\/api\/tickets\/\d+$/);
  await page.getByRole('row').filter({ hasText: 'Cannot access my account' }).click();
  const ticket = TicketDtoSchema.parse(await (await detail).json());
  const hold = gate();
  const endpoint = `**/api/tickets/${ticket.id}/assign`;
  const claim = page.getByRole('button', { name: 'Take request' });
  const resolve = page.getByRole('button', { name: 'Mark resolved' });
  const claimed = { ...ticket, assignedTo, status: ticketStatusDescriptors[TicketStatus.InProgress] };
  await page.route(`**/api/tickets/${ticket.id}/messages`, route => route.fulfill({ json: [] }));
  await page.route(endpoint, async route => {
    await hold.promise;
    await route.fulfill({ json: ticketPayload(claimed) });
  });
  try {
    const sent = page.waitForRequest(endpoint);
    await claim.click();
    await sent;
    await expect(claim).toHaveAttribute('aria-busy', 'true');
    await page.evaluate(value => (window as Window & { __ticketEvent?: (target: string, value: unknown) => void })
      .__ticketEvent?.('TicketUpdated', value), ticketPayload(claimed));
    await expect(resolve).toBeDisabled();
    await expect(resolve).toHaveAttribute('aria-busy', 'false');
    await expect(claim).toHaveCount(0);
    hold.release();
    await expect(resolve).toBeEnabled();
  } finally {
    hold.release();
  }
});

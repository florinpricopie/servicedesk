import { expect, test, type Request } from '@playwright/test';
import { TicketStatus, ticketStatusDescriptors } from '../../../../src/shared/contracts/ticketStatus.js';
import type { Ticket } from '../../../../src/features/tickets/types.js';
import { gate } from '../../../support/async.js';
import { signIn } from '../../../support/signIn.js';
import { waitForApp } from '../../../support/app.js';
import { ticketPayload } from '../../../support/tickets.js';

const receiptPath = '**/api/billing/checkouts/*';
const returnPath = '/?checkout=success&session_id=cs_test_return&keep=yes#requests';

test('a success marker without a checkout reference cannot confirm a payment', async ({ page, request }) => {
  await waitForApp(request);
  let receiptReads = 0;
  await page.route(receiptPath, async route => { receiptReads++; await route.fulfill({ json: { completed: true } }); });
  await signIn(page, 'Client', { path: '/?checkout=success&keep=yes#requests' });
  await expect(page.getByRole('alert')).toContainText('could not identify this checkout');
  await expect(page.getByText('3 support credits available')).toBeVisible();
  await expect(page.getByText('Payment confirmed.', { exact: false })).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'Check payment again' })).toHaveCount(0);
  expect(receiptReads).toBe(0);
  await page.getByRole('button', { name: 'Dismiss payment notice' }).click();
  await expect(page).toHaveURL(/\/requests\?keep=yes#requests$/);
});

test('cancellation is acknowledged without inspecting a purchase or changing credits', async ({ page, request }) => {
  await waitForApp(request);
  let receiptReads = 0;
  await page.route(receiptPath, async route => { receiptReads++; await route.fulfill({ json: { completed: true } }); });
  await page.route('**/api/billing/status', route => route.fulfill({ json: { enabled: true, credits: 3 } }));
  await signIn(page, 'Client', { path: '/?checkout=cancelled&keep=yes#requests' });
  await expect(page.getByRole('status')).toContainText('Checkout cancelled.');
  await expect(page.getByText('3 support credits available')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Buy credits' })).toBeEnabled();
  await expect(page).toHaveURL(/\/requests\?keep=yes#requests$/);
  expect(receiptReads).toBe(0);
});

test('a delayed confirmation survives reload and updates credits only after the owned receipt completes', async ({ page, request }) => {
  await waitForApp(request);
  await page.clock.install();
  let completed = false;
  let reads = 0;
  await page.route(receiptPath, async route => { reads++; await route.fulfill({ json: { completed } }); });
  await page.route('**/api/billing/status', route => route.fulfill({ json: { enabled: true, credits: completed ? 8 : 3 } }));
  await signIn(page, 'Client', { path: returnPath });
  await expect(page.getByRole('status')).toContainText('Confirming your payment.');
  await expect(page.getByText('3 support credits available')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Buy credits' })).toBeDisabled();
  await page.getByRole('navigation').getByRole('link', { name: 'Notifications' }).click();
  await expect(page).toHaveURL(/\/notifications\?checkout=success&session_id=cs_test_return&keep=yes#requests$/);
  const firstReads = reads;
  await page.reload();
  await expect.poll(() => reads).toBeGreaterThan(firstReads);
  await expect(page.getByRole('status')).toContainText('Confirming your payment.');
  completed = true;
  await page.clock.fastForward(2000);
  await expect(page.getByRole('status')).toContainText('Payment confirmed.');
  await expect(page).toHaveURL(/\/notifications\?keep=yes#requests$/);
  await page.goBack();
  await expect(page).toHaveURL(/\/requests\?keep=yes#requests$/);
  await expect(page.getByText('8 support credits available')).toBeVisible();
  await expect(page.getByRole('button', { name: 'Buy credits' })).toBeEnabled();
});

test('automatic checking is bounded and a slow payment can be checked again manually', async ({ page, request }) => {
  await waitForApp(request);
  await page.clock.install();
  let completed = false;
  let reads = 0;
  await page.route(receiptPath, async route => { reads++; await route.fulfill({ json: { completed } }); });
  await page.route('**/api/billing/status', route => route.fulfill({ json: { enabled: true, credits: completed ? 8 : 3 } }));
  await signIn(page, 'Client', { path: returnPath });
  await expect(page.getByRole('status')).toContainText('Confirming your payment.');
  await expect.poll(() => reads).toBeGreaterThan(0);
  await page.clock.fastForward(31_000);
  await expect(page.getByRole('status')).toContainText('still awaiting confirmation');
  const stoppedReads = reads;
  await page.clock.fastForward(60_000);
  expect(reads).toBe(stoppedReads);
  completed = true;
  await page.getByRole('button', { name: 'Check payment again' }).click();
  await expect(page.getByRole('status')).toContainText('Payment confirmed.');
  await expect(page.getByText('8 support credits available')).toBeVisible();
});

test('a stalled request times out and its late response cannot replace a manual retry', async ({ page, request }) => {
  await waitForApp(request);
  await page.clock.install();
  const stalled = gate();
  let ready = false;
  let retry = false;
  await page.route(receiptPath, async route => {
    if (retry) return route.fulfill({ json: { completed: true } });
    ready = true;
    await stalled.promise;
    await route.fulfill({ json: { completed: false } }).catch(() => {});
  });
  await page.route('**/api/billing/status', route => route.fulfill({ json: { enabled: true, credits: retry ? 8 : 3 } }));
  try {
    await signIn(page, 'Client', { path: returnPath });
    await expect.poll(() => ready).toBe(true);
    await page.clock.fastForward(31_000);
    await expect(page.getByRole('status')).toContainText('still awaiting confirmation');
    retry = true;
    await page.getByRole('button', { name: 'Check payment again' }).click();
    await expect(page.getByRole('status')).toContainText('Payment confirmed.');
    stalled.release();
    await expect(page.getByText('8 support credits available')).toBeVisible();
  } finally { stalled.release(); }
});

for (const failure of ['unavailable', 'unknown', 'malformed'] as const) {
  test(`a ${failure} receipt response cannot confirm payment and supports retry`, async ({ page, request }) => {
    await waitForApp(request);
    let retry = false;
    await page.route(receiptPath, route => route.fulfill(retry ? { json: { completed: true } } :
      failure === 'malformed' ? { json: { completed: 'true' } } : { status: failure === 'unknown' ? 404 : 503, body: '' }));
    await page.route('**/api/billing/status', route => route.fulfill({ json: { enabled: true, credits: retry ? 8 : 3 } }));
    await signIn(page, 'Client', { path: returnPath });
    await expect(page.getByRole('alert')).toContainText('could not check your payment');
    await expect(page.getByText('3 support credits available')).toBeVisible();
    retry = true;
    await page.getByRole('button', { name: 'Check payment again' }).click();
    await expect(page.getByRole('status')).toContainText('Payment confirmed.');
    await expect(page.getByText('8 support credits available')).toBeVisible();
  });
}

test('confirmation waits for a successful balance refresh and cancels an older balance read', async ({ page, request }) => {
  await waitForApp(request);
  const old = gate();
  let reads = 0;
  let oldRequest: Request | undefined;
  let oldCancelled = false;
  let balanceWorks = false;
  page.on('requestfailed', (outgoing) => {
    if (outgoing === oldRequest) oldCancelled = true;
  });
  await page.route(receiptPath, route => route.fulfill({ json: { completed: true } }));
  await page.route('**/api/billing/status', async route => {
    if (++reads === 1) {
      oldRequest = route.request();
      await old.promise;
      await route.fulfill({ json: { enabled: true, credits: 3 } }).catch(() => {});
    } else await route.fulfill(balanceWorks ? { json: { enabled: true, credits: 8 } } : { status: 503, body: '' });
  });
  try {
    await signIn(page, 'Client', { path: returnPath });
    await expect(page.getByRole('alert')).toContainText('could not check your payment');
    await expect.poll(() => oldCancelled).toBe(true);
    await expect(page.getByText('Payment confirmed.', { exact: false })).toHaveCount(0);
    balanceWorks = true;
    await page.getByRole('button', { name: 'Check payment again' }).click();
    await expect(page.getByText('8 support credits available')).toBeVisible();
    await expect(page.getByRole('status')).toContainText('Payment confirmed.');
    old.release();
    await expect(page.getByText('8 support credits available')).toBeVisible();
  } finally { old.release(); }
});

test('a ticket-created refresh can supply the current balance during payment confirmation', async ({ page, request }) => {
  await waitForApp(request);
  const receipt = gate();
  const delayedBalance = gate();
  let reads = 0;
  const ticket: Ticket = {
    id: 900001, title: 'Request made during confirmation', description: 'Fictional request.',
    category: 'General', priority: 'Medium', status: ticketStatusDescriptors[TicketStatus.Open],
    createdAt: '2026-11-19T10:00:00Z', createdBy: { id: 1, name: 'Alex Morgan' },
    assignedTo: null,
  };
  await page.route(receiptPath, async (route) => {
    await receipt.promise;
    await route.fulfill({ json: { completed: true } });
  });
  await page.route('**/api/billing/status', async (route) => {
    const read = ++reads;
    if (read === 2) {
      await delayedBalance.promise;
      await route.fulfill({ json: { enabled: true, credits: 8 } }).catch(() => {});
    } else {
      await route.fulfill({ json: { enabled: true, credits: read === 1 ? 3 : 7 } });
    }
  });
  await page.route('**/api/tickets', (route) => route.request().method() === 'POST'
    ? route.fulfill({ status: 201, json: ticketPayload(ticket) })
    : route.continue());
  await page.route(`**/api/tickets/${ticket.id}`, (route) => route.fulfill({ json: ticketPayload(ticket) }));
  try {
    await signIn(page, 'Client', { path: returnPath });
    await expect(page.getByText('3 support credits available')).toBeVisible();
    receipt.release();
    await expect.poll(() => reads).toBe(2);

    await page.getByRole('button', { name: 'New request' }).click();
    const form = page.getByRole('dialog', { name: 'New support request' });
    await form.getByLabel('Subject').fill(ticket.title);
    await form.getByLabel('Description').fill(ticket.description);
    await form.getByRole('button', { name: 'Create request' }).click();
    await expect(page.getByRole('heading', { name: ticket.title })).toBeVisible();
    await expect(page.getByRole('status')).toContainText('Payment confirmed.');
    delayedBalance.release();
    await page.getByRole('link', { name: 'Requests' }).click();
    await expect(page.getByText('7 support credits available')).toBeVisible();
  } finally {
    receipt.release();
    delayedBalance.release();
  }
});

test('logout cancels a delayed receipt and the same JWT cannot restore its payment notice', async ({ page, request }) => {
  await waitForApp(request);
  const receipt = gate();
  let ready = false;
  let login: unknown;
  await page.route('**/api/auth/login', async route => {
    if (login) return route.fulfill({ json: login });
    const response = await route.fetch();
    login = await response.json();
    await route.fulfill({ response });
  });
  await page.route('**/api/billing/status', route => route.fulfill({ json: { enabled: true, credits: 3 } }));
  await page.route(receiptPath, async route => {
    ready = true;
    await receipt.promise;
    await route.fulfill({ json: { completed: true } }).catch(() => {});
  });
  try {
    await signIn(page, 'Client', { path: returnPath });
    await expect.poll(() => ready).toBe(true);
    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page).toHaveURL(/\/login\?keep=yes#requests$/);
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
    receipt.release();
    await page.evaluate(() => new Promise<void>(resolve => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page.getByText('Payment confirmed.', { exact: false })).toHaveCount(0);
    await expect(page.getByText('Confirming your payment.', { exact: false })).toHaveCount(0);
    await expect(page.getByText('3 support credits available')).toBeVisible();
  } finally { receipt.release(); }
});

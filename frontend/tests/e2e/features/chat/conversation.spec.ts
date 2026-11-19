import { gate } from '../../../support/async.js';
import { expect, test, type Page, type Request } from '@playwright/test';
import type { Message } from '../../../../src/features/chat/types.js';
import { waitForApp } from '../../../support/app.js';


async function signIn(page: Page) {
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
  await expect(page.getByText('Loading requests...')).toHaveCount(0);
}

async function openInvoice(page: Page) {
  await page.getByRole('row').filter({ hasText: 'Question about an invoice' }).click();
  await expect(page.getByLabel('Write a message')).toBeVisible();
}

const reply: Message = { id: 900001, ticketId: 0, authorId: 1, authorName: 'Demo Client', content: 'A delayed send completion', createdAt: '2026-11-13T10:00:00Z' };

test('an in-flight chat message blocks resolution without showing it as in progress', async ({ page, request }) => {
  await waitForApp(request);
  const send = gate();
  await page.route(/\/api\/tickets\/\d+\/messages$/, async (route) => {
    if (route.request().method() !== 'POST') return route.continue();
    await send.promise;
    await route.fulfill({ status: 503, json: { message: 'The message could not be sent.' } });
  });
  try {
    await page.goto('/');
    await page.getByRole('button', { name: /^Agent / }).click();
    await page.getByRole('button', { name: 'Sign in' }).click();
    await openInvoice(page);
    const resolve = page.getByRole('button', { name: 'Mark resolved' });
    await expect(resolve).toBeEnabled();

    await page.getByLabel('Write a message').fill('Message before resolution');
    const submit = page.getByRole('button', { name: 'Send message' });
    await submit.click();
    await expect(submit).toBeDisabled();
    await expect(resolve).toBeDisabled();
    await expect(resolve).toHaveAttribute('aria-busy', 'false');

    send.release();
    await expect(page.getByRole('alert')).toContainText('The message could not be sent.');
    await expect(resolve).toBeEnabled();
  } finally {
    send.release();
  }
});

test('sending preserves a newer draft, navigation retains it, and logout clears it', async ({ page, request }) => {
  await waitForApp(request);
  const send = gate();
  let ready = false;
  await page.route(/\/api\/tickets\/\d+\/messages$/, async (route) => {
    if (route.request().method() !== 'POST') return route.continue();
    const id = Number(new URL(route.request().url()).pathname.split('/')[3]);
    ready = true;
    await send.promise;
    await route.fulfill({ json: { ...reply, ticketId: id } });
  });
  try {
    await page.goto('/');
    await signIn(page);
    await openInvoice(page);
    const input = page.getByLabel('Write a message');
    await input.fill(reply.content);
    await page.getByRole('button', { name: 'Send message' }).click();
    await expect.poll(() => ready).toBe(true);
    await input.fill('The next draft must survive');
    const response = page.waitForResponse((response) => response.request().method() === 'POST' && response.url().endsWith('/messages'));
    send.release();
    await (await response).finished();
    await expect(page.getByText(reply.content, { exact: true })).toHaveCount(1);
    await expect(input).toHaveValue('The next draft must survive');
    await expect(page.getByRole('button', { name: 'Send message' })).toBeEnabled();
    await page.getByRole('button', { name: 'All requests' }).click();
    await openInvoice(page);
    await expect(input).toHaveValue('The next draft must survive');
    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await signIn(page);
    await openInvoice(page);
    await expect(input).toHaveValue('');
  } finally {
    send.release();
  }
});

test('an old send cannot populate a new conversation after same-JWT login', async ({ page, request }) => {
  await waitForApp(request);
  const send = gate();
  let ready = false;
  await page.route(/\/api\/tickets\/\d+\/messages$/, async (route) => {
    if (route.request().method() !== 'POST') return route.continue();
    const id = Number(new URL(route.request().url()).pathname.split('/')[3]);
    ready = true;
    await send.promise;
    await route.fulfill({ json: { ...reply, ticketId: id } });
  });
  try {
    await page.goto('/');
    await signIn(page);
    await openInvoice(page);
    await page.getByLabel('Write a message').fill(reply.content);
    await page.getByRole('button', { name: 'Send message' }).click();
    await expect.poll(() => ready).toBe(true);
    const token = await page.evaluate(() => localStorage.getItem('servicedesk_token'));
    expect(token).toBeTruthy();
    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await page.route('**/api/auth/login', async (route) => {
      const response = await route.fetch();
      const body = await response.json() as { user: unknown };
      await route.fulfill({ response, json: { ...body, token } });
    });
    await signIn(page);
    await openInvoice(page);
    expect(await page.evaluate(() => localStorage.getItem('servicedesk_token'))).toBe(token);
    await page.getByLabel('Write a message').fill('Draft in the new session');
    const response = page.waitForResponse((response) => response.request().method() === 'POST' && response.url().endsWith('/messages'));
    send.release();
    await (await response).finished();
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page.getByText(reply.content, { exact: true })).toHaveCount(0);
    await expect(page.getByLabel('Write a message')).toHaveValue('Draft in the new session');
    await expect(page.getByRole('button', { name: 'Send message' })).toBeEnabled();
  } finally {
    send.release();
  }
});

test('a delayed message snapshot cannot restore a previous visit to the same ticket', async ({ page, request }) => {
  await waitForApp(request);
  const snapshot = gate();
  let held = false;
  let ready = false;
  let heldRequest: Request | null = null;
  await page.route(/\/api\/tickets\/\d+\/messages$/, async (route) => {
    if (route.request().method() !== 'GET' || held) return route.continue();
    held = true;
    heldRequest = route.request();
    const id = Number(new URL(route.request().url()).pathname.split('/')[3]);
    ready = true;
    await snapshot.promise;
    await route.fulfill({ json: [{ ...reply, ticketId: id, content: 'Snapshot from the previous visit' }] });
  });
  try {
    await page.goto('/');
    await signIn(page);
    await openInvoice(page);
    await expect.poll(() => ready).toBe(true);
    await page.getByRole('button', { name: 'All requests' }).click();
    await openInvoice(page);
    const response = page.waitForResponse((response) => response.request() === heldRequest);
    snapshot.release();
    await (await response).finished();
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page.getByText('Snapshot from the previous visit', { exact: true })).toHaveCount(0);
    await expect(page.getByLabel('Write a message')).toBeVisible();
  } finally {
    snapshot.release();
  }
});

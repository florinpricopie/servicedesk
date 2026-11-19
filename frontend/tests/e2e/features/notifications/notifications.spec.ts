import { gate } from '../../../support/async.js';
import { expect, test } from '@playwright/test';
import { waitForApp } from '../../../support/app.js';


test('reading during a refresh survives the snapshot without overriding later navigation', async ({ page, request }) => {
  await waitForApp(request);
  const login = await request.post('/api/auth/login', { data: { email: 'client@example.com', password: 'Client123!' } });
  expect(login.ok()).toBe(true);
  const { token } = await login.json() as { token: string };
  const response = await request.get('/api/tickets', { headers: { Authorization: `Bearer ${token}` } });
  expect(response.ok()).toBe(true);
  const tickets = await response.json() as { id: number; title: string }[];
  const invoice = tickets.find((item) => item.title === 'Question about an invoice');
  if (!invoice) throw new Error('The assigned demo ticket is missing.');
  const notification = { id: 900001, ticketId: invoice.id, message: 'A notification racing a refresh', createdAt: new Date().toISOString(), readAt: null };
  const me = gate();
  const snapshot = gate();
  const read = gate();
  let lists = 0;
  let snapshotReady = false;
  let readReady = false;

  // Let the initial workspace load, then use /me completion to trigger a refresh.
  await page.route('**/api/auth/me', async (route) => {
    const response = await route.fetch();
    await me.promise;
    await route.fulfill({ response });
  });
  await page.route('**/api/notifications', async (route) => {
    if (++lists > 1) {
      snapshotReady = true;
      await snapshot.promise;
    }
    await route.fulfill({ json: [notification] });
  });
  await page.route(`**/api/notifications/${notification.id}/read`, async (route) => {
    readReady = true;
    await read.promise;
    await route.fulfill({ status: 204 });
  });

  try {
    await page.goto('/');
    await page.getByRole('button', { name: 'Sign in' }).click();
    const navigation = page.getByRole('navigation', { name: 'Main navigation' });
    await navigation.getByRole('link', { name: 'Notifications' }).click();
    await expect(page.getByText('1 unread notification', { exact: true })).toBeVisible();
    me.release();
    await expect.poll(() => snapshotReady).toBe(true);
    await page.getByRole('button').filter({ hasText: notification.message }).click();
    await expect.poll(() => readReady).toBe(true);
    await page.goBack();
    await expect(page).toHaveURL(/\/requests$/);
    await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();

    const readResponse = page.waitForResponse(`**/api/notifications/${notification.id}/read`);
    read.release();
    await (await readResponse).finished();
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();

    const snapshotResponse = page.waitForResponse('**/api/notifications');
    snapshot.release();
    await (await snapshotResponse).finished();
    await navigation.getByRole('link', { name: 'Notifications' }).click();
    await expect(page.getByText('0 unread notifications', { exact: true })).toBeVisible();
    await expect(page.getByRole('button').filter({ hasText: notification.message })).toHaveCount(1);
  } finally {
    me.release();
    snapshot.release();
    read.release();
  }
});

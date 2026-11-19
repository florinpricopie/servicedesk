import { expect, test } from '@playwright/test';
import { waitForApp } from '../../../support/app.js';

test('disabled checkout shows credits without a purchase action', async ({ page, request }) => {
  await waitForApp(request);
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByText('3 support credits available')).toBeVisible();
  await expect(page.getByText('Test checkout is not configured.', { exact: false })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Buy credits' })).toHaveCount(0);
});

test('a checkout error is shown and permits retry', async ({ page, request }) => {
  await waitForApp(request);
  await page.route('**/api/billing/status', (route) => route.fulfill({ json: { enabled: true, credits: 3 } }));
  let attempts = 0;
  await page.route('**/api/billing/checkout', (route) => {
    attempts++;
    if (attempts === 2) return route.fulfill({ json: { url: '/?checkout=complete' } });
    return route.fulfill({ status: 503, json: { message: 'Test checkout is temporarily unavailable.' } });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  const buy = page.getByRole('button', { name: 'Buy credits' });
  await buy.click();
  await expect(page.getByRole('alert')).toContainText('Test checkout is temporarily unavailable.');
  await expect(buy).toBeEnabled();
  await buy.click();
  await expect.poll(() => attempts).toBe(2);
  await expect(page).toHaveURL(/\?checkout=complete$/);
  await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
});

test('an old checkout response cannot redirect a later session', async ({ page, request }) => {
  await waitForApp(request);
  await page.route('**/api/billing/status', (route) => route.fulfill({ json: { enabled: true, credits: 3 } }));
  let release!: () => void;
  const released = new Promise<void>((resolve) => { release = resolve; });
  let ready = false;
  await page.route('**/api/billing/checkout', async (route) => {
    ready = true;
    await released;
    await route.fulfill({ json: { url: '/checkout-from-old-session' } });
  });
  try {
    await page.goto('/');
    await page.getByRole('button', { name: 'Sign in' }).click();
    const buy = page.getByRole('button', { name: 'Buy credits' });
    await buy.click();
    await expect.poll(() => ready).toBe(true);
    await expect(buy).toBeDisabled();
    await page.getByRole('button', { name: 'Question about an invoice' }).click();
    await page.getByLabel('Write a message').fill('Draft while checkout starts');
    await expect(page.getByRole('button', { name: 'Send message' })).toBeEnabled();
    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await page.getByRole('button', { name: /^Agent / }).click();
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('heading', { name: 'All requests' })).toBeVisible();
    const response = page.waitForResponse('**/api/billing/checkout');
    release();
    await (await response).finished();
    await page.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await expect(page).toHaveURL(/\/requests$/);
    await expect(page.getByRole('heading', { name: 'All requests' })).toBeVisible();
    await expect(page.getByRole('button', { name: 'Buy credits' })).toHaveCount(0);
  } finally {
    release();
  }
});

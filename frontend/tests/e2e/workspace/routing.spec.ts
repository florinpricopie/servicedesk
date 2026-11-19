import { expect, test } from '@playwright/test';
import { waitForApp } from '../../support/app.js';

test('request URLs survive browser history, refresh and login', async ({ page, request }) => {
  await waitForApp(request);
  const signIn = page.getByRole('button', { name: 'Sign in', exact: true });
  const list = page.getByRole('heading', { name: 'My requests' });
  const detail = page.getByRole('heading', { name: 'Question about an invoice' });
  await page.goto('/');
  await expect(page).toHaveURL(/\/login$/);
  await signIn.click();
  await expect(page).toHaveURL(/\/requests$/);
  await page.getByRole('button', { name: 'Question about an invoice' }).click();
  await expect(detail).toBeVisible();
  await expect(page).toHaveURL(/\/requests\/[1-9]\d*$/);
  const requestsLink = page.getByRole('navigation').getByRole('link', { name: 'Requests', exact: true });
  await expect(requestsLink).toHaveAttribute('href', '/requests');
  await expect(requestsLink).toHaveAttribute('aria-current', 'page');
  const path = new URL(page.url()).pathname;

  await page.goBack();
  await expect(list).toBeVisible();
  await page.goForward();
  await expect(detail).toBeVisible();
  await page.reload();
  await expect(detail).toBeVisible();

  await page.getByRole('button', { name: 'Sign out' }).click();
  await page.goto(path + '?source=link#details');
  await expect(page).toHaveURL(/\/login\?source=link#details$/);
  await page.reload();
  await signIn.click();
  await expect(page).toHaveURL(path + '?source=link#details');
  await expect(detail).toBeVisible();

  await page.getByRole('button', { name: 'Sign out' }).click();
  await signIn.click();
  await expect(list).toBeVisible();
  expect(new URL(page.url()).pathname).toBe('/requests');
});

test('invalid and unavailable request URLs show a way back to the list', async ({ page, request }) => {
  await waitForApp(request);
  let invalidReads = 0;
  await page.route('**/api/tickets/not-a-number', async (route) => {
    invalidReads++;
    await route.continue();
  });

  await page.goto('/requests/not-a-number');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page).toHaveURL(/\/requests\/not-a-number$/);
  await expect(page.getByRole('heading', { name: 'Request unavailable' })).toBeVisible();
  expect(invalidReads).toBe(0);

  const missing = page.waitForResponse('**/api/tickets/9007199254740991');
  await page.goto('/requests/9007199254740991');
  expect((await missing).status()).toBe(404);
  await expect(page.getByRole('heading', { name: 'Request unavailable' })).toBeVisible();
  await page.getByRole('button', { name: 'All requests' }).click();
  await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
});

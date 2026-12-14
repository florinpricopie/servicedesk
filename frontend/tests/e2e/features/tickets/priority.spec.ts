import { expect, test } from '@playwright/test';
import { signIn } from '../../../support/signIn.js';
import { waitForApp } from '../../../support/app.js';

test('priority combines with search and survives a visit to a request', async ({ page, request }) => {
  await waitForApp(request);
  await page.setViewportSize({ width: 390, height: 844 });
  await signIn(page, 'Agent');
  const priority = page.getByLabel('Filter by priority');
  const search = page.getByLabel('Search requests');
  await priority.selectOption('High');
  await expect(page.getByText('Question about an invoice')).toHaveCount(0);
  await search.fill('invoice');
  await expect(page.getByText('No matching requests')).toBeVisible();
  await priority.selectOption('Medium');
  await page.getByRole('button', { name: 'Question about an invoice' }).click();
  await page.getByRole('button', { name: 'All requests' }).click();
  await expect(priority).toHaveValue('Medium');
  await expect(search).toHaveValue('invoice');
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
});

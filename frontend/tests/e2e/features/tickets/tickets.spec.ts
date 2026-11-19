import { TicketStatus } from '../../../../src/shared/contracts/ticketStatus.js';
import { expect, test, type Page } from '@playwright/test';
import { waitForApp } from '../../../support/app.js';

async function signIn(page: Page, role: 'Client' | 'Agent') {
  await page.goto('/');
  await page.getByRole('button', { name: new RegExp(`^${role} `) }).click();
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: role === 'Client' ? 'My requests' : 'All requests' })).toBeVisible();
  await expect(page.getByText('Loading requests...')).toHaveCount(0);
}

for (const role of ['Client', 'Agent'] as const) {
  test(`${role} can filter, search and open a request with the keyboard`, async ({ page, request }) => {
    await waitForApp(request);
    await signIn(page, role);
    const account = page.getByRole('row').filter({ hasText: 'Cannot access my account' });
    const invoice = page.getByRole('row').filter({ hasText: 'Question about an invoice' });
    await expect(account).toBeVisible();
    await expect(invoice).toBeVisible();

    const filter = page.getByLabel('Filter by status');
    const search = page.getByLabel('Search requests');
    await filter.selectOption(String(TicketStatus.Open));
    await expect(account).toBeVisible();
    await expect(invoice).toHaveCount(0);
    await search.fill('no matching ticket');
    await expect(page.getByRole('heading', { name: 'No matching requests' })).toBeVisible();
    await search.fill('');
    await filter.selectOption(String(TicketStatus.InProgress));
    await expect(account).toHaveCount(0);
    await expect(invoice).toBeVisible();

    await invoice.getByRole('button', { name: 'Question about an invoice' }).press('Enter');
    await expect(page.getByRole('heading', { name: 'Question about an invoice' })).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Request information' })).toBeVisible();
    await page.getByRole('button', { name: 'All requests' }).click();
    await expect(filter).toHaveValue(String(TicketStatus.InProgress));
    await expect(invoice).toBeVisible();
    await expect(account).toHaveCount(0);
  });
}

test('the client cannot submit an invalid new request', async ({ page, request }) => {
  await waitForApp(request);
  await signIn(page, 'Client');
  await page.getByRole('button', { name: 'New request' }).click();
  const dialog = page.getByRole('dialog', { name: 'New support request' });
  const subject = dialog.getByLabel('Subject');
  await subject.fill('ab');
  await dialog.getByLabel('Description').fill('Fictional request details.');

  let submitted = false;
  page.on('request', (outgoing) => {
    if (outgoing.url().endsWith('/api/tickets') && outgoing.method() === 'POST') submitted = true;
  });
  await dialog.getByRole('button', { name: 'Create request' }).click();
  await expect(dialog).toBeVisible();
  expect(await subject.evaluate((element: HTMLInputElement) => element.validity.tooShort)).toBe(true);
  expect(submitted).toBe(false);
  await dialog.getByRole('button', { name: 'Cancel' }).click();
  await expect(dialog).toHaveCount(0);
});

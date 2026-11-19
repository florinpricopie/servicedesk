import { expect, test, type Page } from '@playwright/test';
import { waitForApp } from '../../support/app.js';

async function expectNoPageOverflow(page: Page) {
  await expect.poll(() => page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true);
}

for (const viewport of [{ width: 1440, height: 1000 }, { width: 390, height: 844 }]) {
  test(`workspace stays usable at ${viewport.width}px`, async ({ page, request }) => {
    await waitForApp(request);
    await page.setViewportSize(viewport);
    await page.route('**/api/notifications', (route) => route.fulfill({ json: [{
      id: 900001, ticketId: 1, message: 'Your support request has a new update.',
      createdAt: '2026-11-13T10:00:00Z', readAt: null,
    }] }));
    await page.goto('/');
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    await expectNoPageOverflow(page);
    await page.getByRole('button', { name: 'Sign in' }).click();
    await expect(page.getByRole('heading', { name: 'My requests' })).toBeVisible();
    const navigation = page.getByRole('navigation', { name: 'Main navigation' });
    await expect(navigation.getByRole('link', { name: 'Requests' })).toHaveAttribute('aria-current', 'page');
    const notifications = navigation.getByRole('link', { name: 'Notifications, 1 unread' });
    await expect(notifications).toBeInViewport();
    const invoice = page.getByRole('row').filter({ hasText: 'Question about an invoice' });
    await expect(invoice).toBeVisible();
    await expect(page.getByText('3 support credits available')).toBeVisible();
    await expectNoPageOverflow(page);
    if (viewport.width === 390) {
      await expect(page.getByLabel('Search requests')).toBeInViewport();
      await expect(page.getByLabel('Filter by status')).toBeInViewport();
      await expect(invoice.getByRole('button', { name: 'Question about an invoice' })).toBeInViewport();
      await expect(invoice.getByText('In progress')).toBeInViewport();
      expect(await page.getByRole('table').evaluate((table) => {
        const container = table.parentElement!;
        return container.scrollWidth <= container.clientWidth;
      })).toBe(true);
    }
    await page.getByRole('button', { name: 'New request', exact: true }).click();
    const dialog = page.getByRole('dialog', { name: 'New support request' });
    await expect(dialog.getByLabel('Subject')).toBeInViewport();
    await expect(dialog.getByRole('button', { name: 'Create request' })).toBeInViewport();
    await expectNoPageOverflow(page);
    await dialog.getByRole('button', { name: 'Close', exact: true }).click();
    await invoice.getByRole('button', { name: 'Question about an invoice' }).click();
    await expect(page.getByLabel('Write a message')).toBeVisible();
    await expect(page.getByRole('heading', { name: 'Request information' })).toBeVisible();
    await expectNoPageOverflow(page);
    await notifications.click();
    await expect(notifications).toHaveAttribute('aria-current', 'page');
    await expect(page.getByText('Your support request has a new update.')).toBeVisible();
    await expectNoPageOverflow(page);
    await page.getByRole('button', { name: 'Sign out' }).click();
    await expect(page.getByRole('heading', { name: 'Sign in' })).toBeVisible();
    expect(await page.evaluate(() => localStorage.getItem('servicedesk_token'))).toBeNull();
  });
}

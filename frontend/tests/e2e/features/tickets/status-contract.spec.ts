import { expect, test } from '@playwright/test';
import { ticketStatuses, isTicketStatus, ticketStatusDescriptors } from '../../../../src/shared/contracts/ticketStatus.js';
import { waitForApp } from '../../../support/app.js';

test('server metadata and ticket IDs match the generated frontend contract', async ({ request }) => {
  await waitForApp(request);
  const login = await request.post('/api/auth/login', { data: { email: 'client@example.com', password: 'Client123!' } });
  expect(login.ok()).toBe(true);
  const { token } = await login.json() as { token: string };
  const headers = { Authorization: `Bearer ${token}` };
  const catalog = await request.get('/api/tickets/statuses', { headers });
  expect(catalog.ok()).toBe(true);
  expect(await catalog.json()).toEqual(ticketStatuses);
  const response = await request.get('/api/tickets', { headers });
  const tickets = await response.json() as { statusId: number; status: string }[];
  expect(tickets.length).toBeGreaterThan(0);
  for (const ticket of tickets) {
    expect(isTicketStatus(ticket.statusId)).toBe(true);
    if (isTicketStatus(ticket.statusId)) expect(ticket.status).toBe(ticketStatusDescriptors[ticket.statusId].code);
  }
});

test('an unknown server status produces an error instead of an actionable ticket', async ({ page, request }) => {
  await waitForApp(request);
  await page.route('**/api/tickets', async (route) => {
    const response = await route.fetch();
    const items = await response.json() as { statusId: number }[];
    const invalid = items.map(item => ({ ...item, statusId: 999 }));
    await route.fulfill({ response, json: invalid });
  });
  await page.goto('/');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toContainText('The server returned an unknown ticket status.');
  await expect(page.getByRole('row').filter({ hasText: 'Question about an invoice' })).toHaveCount(0);
});

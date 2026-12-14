import { expect, test } from '@playwright/test';
import { TicketDtoSchema } from '../../../../src/features/tickets/api/contracts/ticketDto.js';
import { TicketStatus, ticketStatusDescriptors } from '../../../../src/shared/contracts/ticketStatus.js';
import { signIn } from '../../../support/signIn.js';
import { waitForApp } from '../../../support/app.js';
import { gate } from '../../../support/async.js';
import { ticketPayload } from '../../../support/tickets.js';

for (const outcome of ['success', 'failure'] as const) {
  test(`a delayed resolution ${outcome} leaves the next selection alone`, async ({ page, request }) => {
    await waitForApp(request);
    await signIn(page, 'Agent');
    const invoice = page.getByRole('row').filter({ hasText: 'Question about an invoice' });
    const details = page.waitForResponse(/\/api\/tickets\/\d+$/);
    await invoice.click();
    const ticket = TicketDtoSchema.parse(await (await details).json());
    const endpoint = `**/api/tickets/${ticket.id}/status`;
    const hold = gate();
    await page.route(endpoint, async (route) => {
      await hold.promise;
      if (outcome === 'failure') {
        await route.fulfill({ status: 409, json: { message: 'Resolution rejected' } });
      } else {
        await route.fulfill({ json: ticketPayload({ ...ticket, status: ticketStatusDescriptors[TicketStatus.Resolved] }) });
      }
    });

    try {
      const resolve = page.getByRole('button', { name: 'Mark resolved' });
      const sent = page.waitForRequest(endpoint);
      await resolve.click();
      expect((await sent).postDataJSON()).toEqual({ statusId: TicketStatus.Resolved });
      await expect(resolve).toBeDisabled();
      await page.getByRole('button', { name: 'All requests' }).click();
      await page.getByRole('row').filter({ hasText: 'Cannot access my account' }).click();
      const claim = page.getByRole('button', { name: 'Take request' });
      await expect(claim).toBeEnabled();

      const response = page.waitForResponse(endpoint);
      hold.release();
      await (await response).finished();
      await expect(page.getByRole('heading', { name: 'Cannot access my account' })).toBeVisible();
      await expect(claim).toBeEnabled();
      await expect(page.getByRole('alert')).toHaveCount(0);
      await page.getByRole('button', { name: 'All requests' }).click();
      await expect(invoice).toContainText(outcome === 'success' ? 'Resolved' : 'In progress');
    } finally {
      hold.release();
    }
  });
}

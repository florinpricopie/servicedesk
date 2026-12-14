import { TicketDtoSchema } from '../../../src/features/tickets/api/contracts/ticketDto.js';
import { TicketStatus } from '../../../src/shared/contracts/ticketStatus.js';
import { deferred } from '../../support/async.js';
import { expect, test, type Page } from '@playwright/test';
import { waitForApp } from '../../support/app.js';
import { signIn } from '../../support/signIn.js';
import { captureHubSocket, observeHub, reconnect } from '../../support/hub.js';

async function holdNextTicketSnapshot(page: Page) {
  const ready = deferred();
  const release = deferred();
  const done = deferred();
  let hold = true;
  await page.route('**/api/tickets', async (route) => {
    if (!hold || route.request().method() !== 'GET') return route.continue();
    hold = false;
    const response = await route.fetch();
    ready.resolve();
    await release.promise;
    await route.fulfill({ response });
    done.resolve();
  });
  return { ready, release, done };
}

test('shows authentication and API errors', async ({ page, request }) => {
  await waitForApp(request);
  await page.goto('/');
  await page.getByLabel('Password', { exact: true }).fill('incorrect-password');
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('alert')).toHaveText('Incorrect email address or password.');

  await signIn(page, 'Client');
  await page.getByRole('button', { name: 'New request' }).click();
  const dialog = page.getByRole('dialog', { name: 'New support request' });
  await dialog.getByLabel('Subject').fill('Request with an API error');
  await dialog.getByLabel('Description').fill('No real ticket is created by this test.');
  await page.route('**/api/tickets', async (route) => {
    if (route.request().method() === 'POST') {
      await route.fulfill({ status: 409, json: { message: 'You have no support credits remaining.' } });
    } else {
      await route.continue();
    }
  });
  await dialog.getByRole('button', { name: 'Create request' }).click();
  await expect(dialog.getByRole('alert')).toHaveText('You have no support credits remaining.');
});

test('client and agent complete a support request with live chat', async ({ page: client, browser, baseURL, request }) => {
  const agentContext = await browser.newContext({ baseURL });
  const agent = await agentContext.newPage();
  const clientJoined = observeHub(client);
  const agentJoined = observeHub(agent);
  const title = `Smoke request ${Date.now()}`;
  const description = 'A fictional request created by the isolated smoke test.';
  const clientMessage = 'Hello, I need a hand with this request.';
  const agentMessage = 'I can help with that.';
  let clientSnapshot: Awaited<ReturnType<typeof holdNextTicketSnapshot>> | undefined;
  let agentSnapshot: Awaited<ReturnType<typeof holdNextTicketSnapshot>> | undefined;

  try {
    await captureHubSocket(client);
    await captureHubSocket(agent);
    await waitForApp(request);
    await signIn(client, 'Client', { scenario: 'workflow' });
    await expect(client.getByText('3 support credits available')).toBeVisible();
    clientSnapshot = await holdNextTicketSnapshot(client);
    await reconnect(client);
    await clientSnapshot.ready.promise;
    await client.getByRole('button', { name: 'New request' }).click();
    const dialog = client.getByRole('dialog', { name: 'New support request' });
    await dialog.getByLabel('Subject').fill(title);
    await dialog.getByLabel('Description').fill(description);
    await dialog.getByLabel('Category').selectOption('Technical');
    await dialog.getByLabel('Priority').selectOption('High');
    const createdResponse = client.waitForResponse((response) => response.url().endsWith('/api/tickets') && response.request().method() === 'POST');
    await dialog.getByRole('button', { name: 'Create request' }).click();
    const response = await createdResponse;
    expect(response.status()).toBe(201);
    const created = await response.json() as { id: number };
    expect(created.id).toBeGreaterThan(0);
    await expect(client.getByRole('heading', { name: title })).toBeVisible();
    await expect(client.getByText(description)).toBeVisible();
    await expect(client.getByText('Conversation opens after assignment')).toBeVisible();
    // A stale list fetched before creation must not erase the local creation.
    clientSnapshot.release.resolve();
    await clientSnapshot.done.promise;
    await client.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));

    // Exercise the list and open the created ticket again before the agent acts.
    await client.getByRole('button', { name: 'All requests' }).click();
    await expect(client.getByText('2 support credits available')).toBeVisible();
    const row = client.getByRole('row').filter({ hasText: title });
    await expect(row).toBeVisible();
    await row.click();
    await expect(client.getByRole('heading', { name: title })).toBeVisible();

    await signIn(agent, 'Agent', { scenario: 'workflow' });
    agentSnapshot = await holdNextTicketSnapshot(agent);
    await reconnect(agent);
    await agentSnapshot.ready.promise;
    const agentRow = agent.getByRole('row').filter({ hasText: title });
    await expect(agentRow).toBeVisible();
    await agentRow.click();
    await expect(agent.getByRole('heading', { name: title })).toBeVisible();
    await agent.getByRole('button', { name: 'Take request' }).click();
    await expect(agent.getByRole('button', { name: 'Mark resolved' })).toBeVisible();
    await expect(client.getByLabel('Write a message')).toBeVisible();
    await expect(agent.getByLabel('Write a message')).toBeVisible();
    await expect.poll(() => {
      const removed = agentJoined.events.findIndex((event) => event.target === 'TicketRemoved' && event.value === created.id);
      const updated = agentJoined.events.findIndex((event) => {
        if (event.target !== 'TicketUpdated') return false;
        const ticket = TicketDtoSchema.parse(event.value);
        return ticket.id === created.id && ticket.status.id === TicketStatus.InProgress;
      });
      return removed >= 0 && updated > removed;
    }, { message: 'Agent did not receive TicketRemoved followed by TicketUpdated' }).toBe(true);
    await Promise.all([clientJoined.wait(created.id), agentJoined.wait(created.id)]);
    const agentJoins = agentJoined.count(created.id);
    // The delayed pre-claim list must replay remove then update for the winner.
    agentSnapshot.release.resolve();
    await agentSnapshot.done.promise;
    await agent.evaluate(() => new Promise<void>((resolve) => requestAnimationFrame(() => requestAnimationFrame(() => resolve()))));
    await agent.getByRole('button', { name: 'All requests' }).click();
    await expect(agentRow).toContainText('In progress');
    await agentRow.click();
    await expect(agent.getByRole('button', { name: 'Mark resolved' })).toBeVisible();
    await agentJoined.wait(created.id, agentJoins + 1);

    // Neither page reloads: the opposite browser must receive each live message.
    await client.getByLabel('Write a message').fill(clientMessage);
    await client.getByRole('button', { name: 'Send message' }).click();
    await expect(agent.getByText(clientMessage)).toBeVisible();
    await agent.getByLabel('Write a message').fill(agentMessage);
    await agent.getByRole('button', { name: 'Send message' }).click();
    await expect(client.getByText(agentMessage)).toBeVisible();
    await expect(client.getByText(clientMessage)).toHaveCount(1);
    await expect(agent.getByText(agentMessage)).toHaveCount(1);

    const numericResolution = agent.waitForRequest(request => request.method() === 'PATCH' && request.url().endsWith('/status'));
    await agent.getByRole('button', { name: 'Mark resolved' }).click();
    expect((await numericResolution).postDataJSON()).toEqual({ statusId: TicketStatus.Resolved });
    await expect(agent.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
    await expect(client.getByText('This request is resolved. The conversation is read-only.')).toBeVisible();
    await client.getByRole('navigation', { name: 'Main navigation' }).getByRole('link', { name: 'Notifications' }).click();
    await expect(client.getByText('Your ticket has been resolved.')).toBeVisible();

    await agent.getByRole('button', { name: 'Reopen request' }).click();
    await expect(client.getByText('Your ticket has been reopened.')).toBeVisible();
    await client.getByRole('link', { name: 'Requests', exact: true }).click();
    await expect(client.getByText('2 support credits available')).toBeVisible();
    await expect(row).toContainText('In progress');
    await row.click();
    for (const page of [client, agent]) {
      await expect(page.getByLabel('Write a message')).toBeVisible();
      await expect(page.getByText(agentMessage)).toHaveCount(1);
    }
    await expect(agent.getByRole('button', { name: 'Mark resolved' })).toBeVisible();
    const reopenedMessage = 'I have a follow-up after reopening.';
    await client.getByLabel('Write a message').fill(reopenedMessage);
    await client.getByRole('button', { name: 'Send message' }).click();
    await expect(agent.getByText(reopenedMessage)).toHaveCount(1);

    // Hold the agent's request so cancellation commits while resolution is in flight.
    const pendingResolution = deferred();
    const releaseResolution = deferred();
    await agent.route('**/api/tickets/*/status', async route => {
      pendingResolution.resolve();
      await releaseResolution.promise;
      await route.continue();
    }, { times: 1 });
    const conflict = agent.waitForResponse(response => response.url().endsWith('/status')
      && response.request().method() === 'PATCH');
    try {
      await agent.getByRole('button', { name: 'Mark resolved' }).click();
      await pendingResolution.promise;
      await client.getByRole('button', { name: 'Cancel request' }).click();
      for (const page of [client, agent]) {
        await expect(page.getByText('This request is cancelled. The conversation is read-only.')).toBeVisible();
      }
    } finally {
      releaseResolution.resolve();
    }
    expect((await conflict).status()).toBe(409);
    for (const page of [client, agent]) {
      await expect(page.getByLabel('Write a message')).toHaveCount(0);
      await expect(page.getByRole('group', { name: 'Request actions' })).toHaveCount(0);
      await expect(page.getByText(clientMessage)).toHaveCount(1);
      await expect(page.getByText(agentMessage)).toHaveCount(1);
      await expect(page.getByText(reopenedMessage)).toHaveCount(1);
    }
    await agent.getByRole('link', { name: 'Notifications' }).click();
    await expect(agent.getByText('The client cancelled your ticket.')).toBeVisible();
    await client.getByRole('button', { name: 'All requests' }).click();
    await expect(client.getByText('2 support credits available')).toBeVisible();
    await client.getByLabel('Filter by status').selectOption({ label: 'Cancelled' });
    await expect(row).toContainText('Cancelled');
    await row.click();
    await expect(client.getByText(reopenedMessage)).toBeVisible();
  } finally {
    clientSnapshot?.release.resolve();
    agentSnapshot?.release.resolve();
    await agentContext.close();
  }
});

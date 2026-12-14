import { expect, type Page } from '@playwright/test';

type Role = 'Client' | 'Agent';
type Scenario = 'reconnect' | 'latejoin' | 'workflow';

export async function signIn(page: Page, role: Role, options: {
  scenario?: Scenario;
  path?: string | null;
} = {}) {
  const { scenario, path = '/' } = options;
  if (path !== null) await page.goto(path);
  await page.getByRole('button', { name: role + ' demo account' }).click();
  if (scenario) {
    await page.getByLabel('Email address').fill(`${scenario}-${role.toLowerCase()}@example.invalid`);
  }
  await page.getByRole('button', { name: 'Sign in' }).click();
  await expect(page.getByRole('heading', { name: role === 'Client' ? 'My requests' : 'All requests' })).toBeVisible();
  await expect(page.getByRole('table', { name: 'Requests' })).toBeVisible();
}

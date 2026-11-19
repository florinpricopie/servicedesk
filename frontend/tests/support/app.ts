import { expect, type APIRequestContext } from '@playwright/test';

export async function waitForApp(request: APIRequestContext) {
  await expect.poll(async () => {
    try {
      const [ui, health] = await Promise.all([request.get('/'), request.get('/api/health')]);
      return ui.ok() && health.ok();
    } catch {
      return false;
    }
  }, { message: 'The isolated UI and API did not become ready', timeout: 60_000 }).toBe(true);
}

import { defineConfig, devices } from '@playwright/test';

// The smoke test creates a ticket and consumes a credit. Require an explicit
// URL so it cannot accidentally target the normal development instance.
const baseURL = process.env.SMOKE_BASE_URL;
if (!baseURL) throw new Error('Set SMOKE_BASE_URL to the URL of an isolated ServiceDesk instance.');

export default defineConfig({
  projects: [
    { name: 'unit', testDir: './tests/unit' },
    { name: 'browser', testDir: './tests/e2e', testIgnore: '**/workflows/**' },
    // This flow consumes a demo credit. Keep it after the checks which expect
    // fresh demo balances, regardless of feature-folder discovery order.
    { name: 'workflow', testDir: './tests/e2e/workflows', dependencies: ['browser'] },
  ],
  timeout: 120_000,
  expect: { timeout: 15_000 },
  workers: 1,
  retries: 0,
  reporter: 'line',
  outputDir: process.env.PLAYWRIGHT_OUTPUT_DIR || 'test-results',
  use: { ...devices['Desktop Chrome'], baseURL, screenshot: 'only-on-failure' },
});

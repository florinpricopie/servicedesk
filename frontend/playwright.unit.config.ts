import { defineConfig } from '@playwright/test';

// Pure functions only: no server URL, Docker or browser installation required.
export default defineConfig({
  testDir: './tests/unit',
  timeout: 10_000,
  workers: 1,
  retries: 0,
  reporter: 'line',
  outputDir: process.env.PLAYWRIGHT_OUTPUT_DIR || 'test-results',
});

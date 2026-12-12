import { defineConfig, devices } from '@playwright/test';
import base from './playwright.config';
import { FUNC_URL } from './fixtures/funcServer';

/**
 * UI2-C · the functional and integration suite (tests/20-func), the UI's gate. It brings up its own
 * fresh Kmila.Web on :5301 with an empty HOME (fixtures/funcGlobalSetup.ts) and stops it at the end;
 * it never reuses the :5299 instance or its data. Run it with `run-func.sh`.
 *
 * - func-escritorio: 1440×900, every test but the @movil ones;
 * - func-movil: 390×844 with touch, only the tests tagged @movil.
 */
export default defineConfig({
  ...base,
  testDir: './tests/20-func',
  outputDir: './test-results/func',
  globalSetup: require.resolve('./fixtures/funcGlobalSetup'),
  globalTeardown: require.resolve('./fixtures/funcGlobalTeardown'),
  webServer: undefined,
  workers: 1,
  fullyParallel: false,
  retries: 0,
  timeout: 120_000,
  reporter: [['list'], ['html', { open: 'never', outputFolder: process.env.KMILA_FUNC_REPORT ?? 'playwright-report/func' }]],
  use: { ...base.use, baseURL: FUNC_URL },
  projects: [
    {
      name: 'func-escritorio',
      use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 900 } },
      grepInvert: /@movil/,
    },
    {
      name: 'func-movil',
      use: { ...devices['Desktop Chrome'], viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true },
      grep: /@movil/,
    },
  ],
});

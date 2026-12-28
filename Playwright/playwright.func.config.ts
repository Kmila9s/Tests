import { defineConfig, devices } from '@playwright/test';
import base from './playwright.config';
import { FUNC_SUFFIX, FUNC_URL } from './fixtures/funcServer';
import { wait } from './fixtures/funcTime';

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
  outputDir: `./test-results/func${FUNC_SUFFIX}`,
  globalSetup: require.resolve('./fixtures/funcGlobalSetup'),
  globalTeardown: require.resolve('./fixtures/funcGlobalTeardown'),
  webServer: undefined,
  workers: 1,
  fullyParallel: false,
  retries: 0,
  // KMILA_FUNC_TIME_FACTOR (fixtures/funcTime.ts) scales every default wait on a slower machine.
  timeout: wait(120_000),
  expect: { ...base.expect, timeout: wait(base.expect?.timeout ?? 5_000) },
  reporter: [['list'], ['html', { open: 'never', outputFolder: process.env.KMILA_FUNC_REPORT ?? `playwright-report/func${FUNC_SUFFIX}` }]],
  // In the CI (homelab) a failure keeps its trace without screenshots and no video: the report of a run with a few
  // failures went over the instance's artifact limit (413, job 4159, 2026-12-19). On the Mac, as base.
  use: {
    ...base.use,
    baseURL: FUNC_URL,
    ...(process.env.CI ? { video: 'off' as const, trace: { mode: 'retain-on-failure' as const, screenshots: false } } : {}),
  },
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

import { test as base, expect, Page, Download, Request, Response } from '@playwright/test';
import * as fs from 'fs';
import { wait } from './funcTime';

/**
 * UI2-C · the base of every functional test (tests/20-func).
 *
 * - Error budget: an uncaught page error, a `console.error`, a failed request or a 5xx response fails
 *   the test, with the list of what happened. The exceptions are explicit and each says why it is
 *   allowed (ALLOWED_* below); nothing is swallowed.
 * - The satisfaction prompt (12 % of navigations, at random) is closed whenever it shows up, so it
 *   never covers what a test clicks.
 * - `mode` sets the UI mode (`kmila-ui-mode`) before the first page loads: tests say which mode
 *   they exercise. The language is the server's (SQLite, shared by every browser); a fresh instance
 *   starts in English, and only the tests that check a language change it (and put it back).
 */

/** Console errors that are not faults of the App, each with its reason. */
const ALLOWED_CONSOLE: { re: RegExp; why: string }[] = [
  // Monaco's AMD loader and another library both define an anonymous module; it is the same warning
  // the lesson specs allow (06-lessons/lessons.spec.ts) and changes nothing on the page.
  { re: /Can only have one anonymous define call/, why: 'Monaco AMD loader notice, also allowed by 06-lessons' },
];

/** Failed requests that are expected, each with its reason. */
const ALLOWED_REQUEST_FAILURES: { test: (r: Request) => boolean; why: string }[] = [
  // Leaving a page cancels what it was still fetching (Chromium reports net::ERR_ABORTED).
  { test: (r) => /ERR_ABORTED/.test(r.failure()?.errorText ?? ''), why: 'a navigation cancels pending fetches' },
  // A blob: URL made for a download is revoked by the App 2 s later (kmilaDownloadText/Bytes).
  { test: (r) => r.url().startsWith('blob:'), why: 'download blobs are revoked after the download starts' },
];

export type UiMode = 'simple' | 'advanced';

export interface FuncOptions {
  /** The UI mode set before the first load. */
  mode: UiMode;
}

export const test = base.extend<FuncOptions & { errors: string[] }>({
  mode: ['simple', { option: true }],

  errors: async ({}, use) => {
    await use([]);
  },

  page: async ({ page, mode, errors }, use, testInfo) => {
    await page.addInitScript((m) => {
      try {
        localStorage.setItem('kmila-ui-mode', m);
      } catch {
        // about:blank has no storage; the script runs again on every navigation to the App.
      }
    }, mode);

    page.on('pageerror', (e) => errors.push(`page error: ${e.message}`));
    page.on('console', (m) => {
      if (m.type() !== 'error') return;
      const text = m.text();
      if (!ALLOWED_CONSOLE.some((a) => a.re.test(text))) errors.push(`console.error: ${text}`);
    });
    page.on('requestfailed', (r) => {
      if (!ALLOWED_REQUEST_FAILURES.some((a) => a.test(r)))
        errors.push(`request failed: ${r.method()} ${r.url()} — ${r.failure()?.errorText ?? '?'}`);
    });
    page.on('response', (r: Response) => {
      if (r.status() >= 500) errors.push(`HTTP ${r.status()} for ${r.request().method()} ${r.url()}`);
    });

    await page.addLocatorHandler(page.locator('.satisfaction-prompt'), async (prompt) => {
      await prompt.locator('.satisfaction-prompt__close').click();
    }, { noWaitAfter: false });

    await use(page);

    expect(errors, `«${testInfo.title}»: the browser reported errors during the test`).toEqual([]);
  },
});

export { expect };

/** A unique name for something a test creates (projects, files), readable in the report. */
export function unique(prefix: string): string {
  return `${prefix}-${Date.now().toString(36)}`;
}

/** What a download produced: its suggested name and its bytes. */
export interface Downloaded {
  name: string;
  bytes: Buffer;
  text: string;
}

/** Runs `action` and returns the file it downloads. */
export async function downloadOf(page: Page, action: () => Promise<unknown>, what: string): Promise<Downloaded> {
  const [download]: [Download, unknown] = await Promise.all([
    page.waitForEvent('download', { timeout: wait(30_000) }).catch((e) => {
      throw new Error(`${what}: no download started within 30 s`, { cause: e });
    }),
    action(),
  ]);
  const file = await download.path();
  if (!file) throw new Error(`${what}: the download «${download.suggestedFilename()}» has no file (failed: ${await download.failure()})`);
  const bytes = fs.readFileSync(file);
  return { name: download.suggestedFilename(), bytes, text: bytes.toString('utf8') };
}

export { wait, waitText, TIME_FACTOR } from './funcTime';

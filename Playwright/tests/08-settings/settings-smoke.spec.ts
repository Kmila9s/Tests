import { test, expect } from '@playwright/test';

/**
 * Phase 08 — settings smoke.
 *
 * Theme, text-size and language live in Settings → Apariencia. Theme and
 * text size are segmented radio groups (`theme-switcher`, `text-size-switcher`);
 * the language picker is a menu (`language-changer`) whose items are
 * `language-{code}`.
 */
test.describe('Settings — Appearance smoke', () => {
  test.beforeEach(async ({ page }) => {
    await page.goto('/settings');
    await expect(page.getByTestId('settings-page')).toBeVisible({ timeout: 15_000 });
  });

  test('theme switcher cycles data-bs-theme', async ({ page }) => {
    // Options in order: light, dark, auto. Blazor re-renders them after the
    // theme changes, so wait for them before each click.
    await expect
      .poll(async () => page.getByTestId('theme-switcher').getByRole('radio').count(), {
        timeout: 15_000,
      })
      .toBeGreaterThanOrEqual(3);

    const options = page.getByTestId('theme-switcher').getByRole('radio');
    await options.nth(1).dispatchEvent('click');
    await expect.poll(
      async () => page.evaluate(() => document.documentElement.getAttribute('data-bs-theme')),
      { timeout: 5_000 },
    ).toBe('dark');

    // After the theme change re-render, re-resolve the locator and click again.
    await expect
      .poll(async () => page.getByTestId('theme-switcher').getByRole('radio').count(), {
        timeout: 5_000,
      })
      .toBeGreaterThanOrEqual(3);
    await page.getByTestId('theme-switcher').getByRole('radio').first().dispatchEvent('click');
    await expect.poll(
      async () => page.evaluate(() => document.documentElement.getAttribute('data-bs-theme')),
      { timeout: 5_000 },
    ).toBe('light');
  });

  test('text-size switcher updates --user-text-scale', async ({ page }) => {
    const row = page.getByTestId('text-size-switcher');
    await expect(row).toBeVisible();

    const tabs = row.getByRole('radio');
    // Pick the last one (xl scale = 1.20).
    await tabs.last().click();
    await expect.poll(
      async () =>
        page.evaluate(() =>
          getComputedStyle(document.documentElement).getPropertyValue('--user-text-scale').trim(),
        ),
      { timeout: 5_000 },
    ).toMatch(/^1\.(1|2)/);

    // Reset to md (middle tab).
    const count = await tabs.count();
    await tabs.nth(Math.floor(count / 2)).click();
    await expect.poll(
      async () =>
        page.evaluate(() =>
          getComputedStyle(document.documentElement).getPropertyValue('--user-text-scale').trim(),
        ),
      { timeout: 5_000 },
    ).toMatch(/^(1|0\.9)/);
  });

  test('language picker flips a canary string', async ({ page }) => {
    const projectsLink = page.locator('a[href="/projects"]').first();
    const before = (await projectsLink.innerText()).trim();

    // The menu mounts its items only while open.
    await page.getByTestId('language-changer').click();
    const options = page.locator('[data-testid^="language-"]:not([data-testid="language-changer"])');
    await expect(options.first()).toBeVisible();
    // Read the codes from the item ids — order matches the rendered list of languages.
    const codes = (await options.evaluateAll((els) => els.map((el) => el.getAttribute('data-testid') ?? '')))
      .map((id) => id.replace('language-', '').toUpperCase());
    const currentIsEn = before.toLowerCase().includes('project');
    const target = currentIsEn ? 'ES' : 'EN';
    const targetIdx = codes.indexOf(target);
    expect(targetIdx).toBeGreaterThanOrEqual(0);

    await options.nth(targetIdx).dispatchEvent('click');

    await expect
      .poll(async () => (await projectsLink.innerText()).trim(), { timeout: 5_000 })
      .not.toBe(before);
  });
});

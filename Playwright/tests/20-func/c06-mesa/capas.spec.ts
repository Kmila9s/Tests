import { Locator, Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { designReady, simulate, COUNTER } from '../../../helpers/funcEditor';

/**
 * UI2-I1 / I2 · the editor's layers in Advanced: every menu opens in the browser's top layer, whole and above
 * every view (at 1024 px the runs menu was cut by a column divider and the panels' ⋯ by Monaco's minimap and
 * the rail), and Esc leaves every full screen (a maximized panel, the schematic, Visual), but first closes an
 * open menu.
 */
test.use({ mode: 'advanced', viewport: { width: 1024, height: 768 } });

/** How many of 9 points of `panel` (a 3×3 grid inside it) are the panel itself, not something drawn over it. */
async function visiblePoints(panel: Locator): Promise<{ seen: number; covers: string[] }> {
  return panel.evaluate((p) => {
    const r = p.getBoundingClientRect();
    let seen = 0;
    const covers = new Set<string>();
    for (const fx of [0.1, 0.5, 0.9]) for (const fy of [0.1, 0.5, 0.9]) {
      const x = r.left + r.width * fx, y = r.top + r.height * fy;
      const hit = document.elementFromPoint(x, y);
      if (hit && p.contains(hit)) seen++;
      else covers.add(hit ? `${hit.tagName.toLowerCase()}.${String(hit.className).split(' ')[0]}` : `outside the window at ${Math.round(x)},${Math.round(y)}`);
    }
    return { seen, covers: [...covers] };
  });
}

/** Opens the menu of `trigger`, checks it is whole and in the top layer, and closes it with Esc. */
async function menuIsWhole(page: Page, trigger: Locator, what: string) {
  await trigger.click();
  const id = await trigger.getAttribute('aria-controls');
  expect(id, `${what}: its trigger should name its menu (aria-controls)`).toBeTruthy();
  const panel = page.locator(`[id="${id}"]`);
  await expect(panel, `${what}: the menu should open`).toBeVisible();
  expect(await panel.evaluate((p) => p.matches(':popover-open')), `${what}: the menu should be in the top layer (popover)`).toBe(true);
  const { seen, covers } = await visiblePoints(panel);
  expect(seen, `${what}: all 9 sample points of the menu should be the menu; covered by ${covers.join(', ')}`).toBe(9);
  await page.keyboard.press('Escape');
  await expect(panel, `${what}: Esc should close the menu`).toBeHidden();
}

test('every menu of the editor opens whole, above the other views, at 1024 px', async ({ page }) => {
  const ctx = await designReady(page, 'c6-capas', 'cnt', COUNTER);
  await simulate(page, ctx, 'q');

  await menuIsWhole(page, page.getByTestId('timeline-runs'), 'the runs menu');
  for (const panel of ['design', 'inspector', 'waves']) {
    const trigger = page.getByTestId(`wb-menu-${panel}`);
    if (await trigger.isVisible()) await menuIsWhole(page, trigger, `the ⋯ of the ${panel} panel`);
  }
  await menuIsWhole(page, page.locator('.file-row__menu-btn').first(), 'the menu of a file row');

  await page.getByTestId('view-circuit').click();
  await expect(page.locator('svg.schematic-svg'), 'the schematic should draw the built design').toBeVisible({ timeout: wait(20_000) });
  await menuIsWhole(page, page.getByTestId('schem-style'), 'the schematic style menu');

  await page.getByTestId('view-visual').click();
  await menuIsWhole(page, page.getByTestId('visual-more-toggle'), 'the ⋯ of Visual');
});

test('Esc leaves every full screen (a maximized panel, the schematic, Visual) and first closes an open menu', async ({ page }) => {
  const ctx = await designReady(page, 'c6-esc', 'cnt', COUNTER);
  await simulate(page, ctx, 'q');
  const workbench = page.getByTestId('workbench');

  await page.getByTestId('wb-max-waves').click();
  await expect(workbench, 'the waves panel should be maximized').toHaveAttribute('data-kmila-fullscreen', 'on');
  const menuTrigger = page.getByTestId('wb-menu-waves');
  await menuTrigger.click();
  const menu = page.locator(`[id="${await menuTrigger.getAttribute('aria-controls')}"]`);
  await expect(menu, 'the waves panel menu should open').toBeVisible();
  await page.keyboard.press('Escape');
  await expect(menu, 'the first Esc closes the menu').toBeHidden();
  await expect(workbench, 'the first Esc closes the menu and leaves the panel maximized').toHaveAttribute('data-kmila-fullscreen', 'on');
  await page.keyboard.press('Escape');
  await expect(workbench, 'the next Esc restores the panel').toHaveAttribute('data-kmila-fullscreen', 'off');

  await page.getByTestId('view-circuit').click();
  const schematic = page.locator('.schematic-viewer');
  await expect(page.locator('svg.schematic-svg'), 'the schematic should draw the built design').toBeVisible({ timeout: wait(20_000) });
  await schematic.locator('[data-kmila-fullscreen-toggle]').click();
  await expect(schematic, 'the schematic should go full screen').toHaveAttribute('data-kmila-fullscreen', 'on');
  await page.keyboard.press('Escape');
  await expect(schematic, 'Esc should leave the schematic\'s full screen').toHaveAttribute('data-kmila-fullscreen', 'off');

  await page.getByTestId('view-visual').click();
  const visual = page.getByTestId('visual-panel');
  await page.getByTestId('visual-more-toggle').click();
  await page.getByTestId('visual-fullscreen').click();
  await expect(visual, 'Visual should go full screen').toHaveAttribute('data-kmila-fullscreen', 'on');
  await expect(page.getByTestId('visual-fullscreen-exit'), 'in full screen its exit button is in sight').toBeVisible();
  await page.keyboard.press('Escape');
  await expect(visual, 'Esc should leave Visual\'s full screen').toHaveAttribute('data-kmila-fullscreen', 'off');
});

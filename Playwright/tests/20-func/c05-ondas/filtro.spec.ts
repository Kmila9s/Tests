import { Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { designReady, simulate, COUNTER } from '../../../helpers/funcEditor';

/**
 * UI2-I3 · the schematic's trace filter outlives its info panel: a gate's ✕ only closes the panel, dragging the
 * canvas keeps the filter, and only a click on empty space (on the drawing or the area around it) drops it.
 * Advanced, in every style of the schematic.
 */
test.use({ mode: 'advanced' });

/** A point of the schematic's body where nothing but the canvas is (no gate, wire, port or panel). */
async function emptyPoint(page: Page): Promise<{ x: number; y: number }> {
  const p = await page.locator('.schematic-viewer__body').evaluate((body) => {
    const r = body.getBoundingClientRect();
    const svg = body.querySelector('svg.schematic-svg');
    for (let fy = 0.95; fy > 0.05; fy -= 0.05) for (let fx = 0.05; fx < 0.95; fx += 0.05) {
      const x = r.left + r.width * fx, y = r.top + r.height * fy;
      const hit = document.elementFromPoint(x, y);
      if (hit === body || hit === svg) return { x, y };
    }
    return null;
  });
  expect(p, 'the schematic should have some empty canvas to click').not.toBeNull();
  return p!;
}

test('closing a gate\'s panel keeps its trace filter; dragging the canvas keeps it; a click on empty space drops it', async ({ page }) => {
  const ctx = await designReady(page, 'c5-filtro', 'cnt', COUNTER);
  await simulate(page, ctx, 'q');
  await page.getByTestId('view-circuit').click();
  const svg = page.locator('svg.schematic-svg');
  await expect(svg, 'the schematic should draw the built design').toBeVisible({ timeout: wait(20_000) });

  const styles = await (async () => {
    await page.getByTestId('schem-style').click();
    await expect(page.getByTestId('schem-style-item').first(), 'the style menu should open').toBeVisible();
    const all = await page.getByTestId('schem-style-item').evaluateAll((items) => items.map((i) => i.getAttribute('data-style')!));
    await page.keyboard.press('Escape');
    return all;
  })();
  expect(styles.length, 'the schematic offers its styles').toBeGreaterThan(1);

  for (const style of styles) {
    await page.getByTestId('schem-style').click();
    await page.locator(`[data-testid="schem-style-item"][data-style="${style}"]`).click();
    await expect(page.locator('.schematic-style-select'), `the style should become «${style}»`).toHaveAttribute('data-render-mode', style);

    await page.locator('.schematic-cell').first().click();
    await expect(page.locator('.schematic-info'), `${style}: a click on a gate opens its panel`).toBeVisible();
    await expect(svg, `${style}: and filters the drawing to its trace`).toHaveClass(/has-selection/);

    await page.getByTestId('schem-info-close').click();
    await expect(page.locator('.schematic-info'), `${style}: the ✕ closes the panel`).toHaveCount(0);
    await expect(svg, `${style}: and keeps the trace filter`).toHaveClass(/has-selection/);

    const from = await emptyPoint(page);
    await page.mouse.move(from.x, from.y);
    await page.mouse.down();
    await page.mouse.move(from.x - 60, from.y - 30, { steps: 6 });
    await page.mouse.up();
    await expect(svg, `${style}: dragging the canvas is not a click outside: the filter stays`).toHaveClass(/has-selection/);

    const at = await emptyPoint(page);
    await page.mouse.click(at.x, at.y);
    await expect(svg, `${style}: a click on empty space drops the filter`).not.toHaveClass(/has-selection/);
  }
});

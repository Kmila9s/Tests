import { Page } from '@playwright/test';
import { test, expect, downloadOf, wait } from '../../../fixtures/func';
import { visualMenu, shownTick, widgets } from '../../../helpers/funcVisual';

/** /visual/{project} in every window (its page bar whole, its columns to the bottom) and the SVG it exports. */
test.use({ mode: 'advanced' });

/** Opens the example `id` as a project, on /visual/{project}. */
async function exampleOnVisual(page: Page, id: string) {
  await page.goto('/projects');
  await page.getByTestId('projects-examples').click();
  await page.locator(`[data-testid="projects-examples-drawer"].is-open button.examples-gallery-card[data-example-id="${id}"]`).click();
  await expect(page, `opening the example «${id}» creates its project`).toHaveURL(/\/editor\/\d+/, { timeout: wait(15_000) });
  await page.goto(page.url().replace(/\/editor\/(\d+).*/, '/visual/$1'));
  await expect(widgets(page).first(), `the board of «${id}» should show its widgets`).toBeVisible({ timeout: wait(20_000) });
}

test('the page bar spans the page and the columns reach the bottom, in every window', async ({ page }) => {
  await exampleOnVisual(page, 'demo');
  for (const [width, height] of [[390, 844], [768, 1024], [1024, 768], [1440, 900], [844, 390]]) {
    await page.setViewportSize({ width, height });
    const at = `${width}×${height}`;
    const bar = await page.getByTestId('visual-pagebar').evaluate((b) => {
      const box = b.getBoundingClientRect(), content = b.closest('.content')!.getBoundingClientRect();
      return { left: box.left - content.left, right: content.right - box.right };
    });
    expect.soft(Math.abs(bar.left) < 1 && Math.abs(bar.right) < 1,
      `${at}: the page bar should span the page exactly; it leaves ${bar.left} px on the left and ${bar.right} px on the right (negative: cut)`).toBe(true);
    const short = await page.locator('.vis-pal-col, .vis-insp-col').evaluateAll((all) => all.filter((c) => getComputedStyle(c).position === 'static')
      .map((c) => ({ column: c.className, gap: c.parentElement!.getBoundingClientRect().bottom - c.getBoundingClientRect().bottom })).filter((c) => Math.abs(c.gap) > 1));
    expect.soft(short, `${at}: the palette and the inspector, when they are columns, should reach the bottom (gap in px)`).toEqual([]);
  }
});

test('the SVG a running board exports is well-formed and holds every widget', async ({ page }) => {
  await exampleOnVisual(page, 'demo');
  await page.getByTestId('visual-run').click();
  await expect.poll(() => shownTick(page), { message: 'the run should advance its ticks', timeout: wait(30_000) }).toBeGreaterThan(5);
  const onBoard = await widgets(page).count();
  const file = await downloadOf(page, () => visualMenu(page, 'visual-export-svg'), 'the SVG export');
  await page.getByTestId('visual-stop').click();
  const read = await page.evaluate((text) => {
    const doc = new DOMParser().parseFromString(text, 'image/svg+xml');
    return { error: doc.querySelector('parsererror')?.textContent ?? '', widgets: doc.querySelectorAll('.kviz-widget').length };
  }, file.text);
  expect(read.error, 'a browser shows nothing of a file that is not well-formed XML').toBe('');
  expect(read.widgets, 'it should hold every widget of the board').toBe(onBoard);
});

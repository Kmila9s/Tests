import { Locator, Page } from '@playwright/test';
import { expect } from '../fixtures/func';

/**
 * UI2-C6 · the editor's workbench in Advanced (from 64em it lays out zones). What the functional tests share:
 * a stack's header, the zone dividers, ⋯ › Vista, a panel's ⋯ menu and a pointer drag the way a mouse does it
 * (kmila-ui.js initPanelDrag / initFloats listen to pointer events, not to HTML drag and drop).
 * 13-ui2/workbench.spec.ts keeps its own copies (decision 3 of the plan: the older specs are not touched).
 */

/** The header of the stack that holds `panel` (one per stack in the wide workbench). */
export const head = (page: Page, panel: string) => page.locator(`.wb > .wb-head[data-panels~="${panel}"]`);

/** Every stack header on show. */
export const heads = (page: Page) => page.locator('.wb > .wb-head');

/** The divider of a zone (its `aria-valuenow` is the zone's size in % of the workbench). */
export const zoneDivider = (page: Page, zone: 'Left' | 'Right' | 'Bottom') =>
  page.locator(`.wb-div[data-kind="zone"][data-zone="${zone}"]`);

/** The size of each zone on show, in % (a zone with nothing on show has no divider). */
export async function zoneSizes(page: Page): Promise<Record<string, number>> {
  return page.evaluate(() => Object.fromEntries([...document.querySelectorAll<HTMLElement>('.wb-div[data-kind="zone"]')]
    .map((d) => [d.dataset.zone ?? '?', Number(d.getAttribute('aria-valuenow'))])));
}

/** Opens ⋯ › Vista (presets, what shows in this view, save). */
export async function openView(page: Page) {
  await page.getByTestId('editor-more').click();
  await page.getByTestId('editor-more-view').click();
  await expect(page.getByTestId('wb-view'), '⋯ › Vista should open').toBeVisible();
}

export async function closeView(page: Page) {
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('wb-view'), 'Esc should close ⋯ › Vista').toBeHidden();
}

/** Picks `item` (a test id) in the ⋯ menu of the stack whose open panel is `panel`. */
export async function panelMenu(page: Page, panel: string, item: string) {
  await page.getByTestId(`wb-menu-${panel}`).click();
  await page.getByTestId(item).click();
}

/** The centre of `target`, or of the point `at` inside it in fractions of its box. */
async function pointIn(target: Locator, at = { x: 0.5, y: 0.5 }) {
  const b = await target.boundingBox();
  if (!b) throw new Error(`the drag target ${target} is not on show`);
  return { x: b.x + b.width * at.x, y: b.y + b.height * at.y };
}

/**
 * Drags `handle` with the mouse to `to` (a point, or a locator and where inside it): down, past the 6 px that
 * start a drag, then there in steps (each step is a pointermove the workbench reads), and up.
 */
export async function pointerDrag(page: Page, handle: Locator, to: { x: number; y: number } | { target: Locator; at?: { x: number; y: number } }) {
  const from = await pointIn(handle);
  const end = 'target' in to ? await pointIn(to.target, to.at) : to;
  await page.mouse.move(from.x, from.y);
  await page.mouse.down();
  await page.mouse.move(from.x + 10, from.y + 4, { steps: 2 });
  await page.mouse.move(end.x, end.y, { steps: 12 });
  await page.mouse.up();
}

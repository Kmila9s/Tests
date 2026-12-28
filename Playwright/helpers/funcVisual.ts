import { Page } from '@playwright/test';
import { expect, wait } from '../fixtures/func';
import { newEditor } from './funcEditor';

/**
 * UI2-C6 · the Visual (a canvas of widgets wired to the design's ports). What its functional tests share: a
 * design to wire, the project open on /visual/{id}, the widgets on the canvas and the ⋯ menu.
 */

/** A lamp: a switch's input drives an LED's output (one port each, so each widget pin has one choice). */
export const LAMP = `library ieee;
use ieee.std_logic_1164.all;

entity lamp is
  port (sw : in std_logic; led : out std_logic);
end entity;

architecture rtl of lamp is
begin
  led <= sw;
end architecture;
`;

/** A new project whose main.vhd is the lamp, open on /visual/{id} with the entity loaded. */
export async function lampOnVisualPage(page: Page, prefix: string) {
  const ctx = await newEditor(page, prefix);
  await ctx.editor.files.openFile('main.vhd');
  await ctx.monaco.waitForReady();
  await ctx.monaco.setValue(LAMP);
  await expect(page.getByTestId('editor-save'), 'the edit should mark main.vhd as changed').toBeVisible({ timeout: wait(5_000) });
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), 'main.vhd should be saved').toBeHidden({ timeout: wait(5_000) });
  const id = page.url().match(/\/editor\/(\d+)/)?.[1];
  if (!id) throw new Error(`the editor's URL ${page.url()} has no project id`);
  await openVisualPage(page, id);
  return { ...ctx, id };
}

/** Opens /visual/{id} and waits until the design's top entity is read (its name in the page bar). */
export async function openVisualPage(page: Page, id: string, entity = 'lamp') {
  await page.goto(`/visual/${id}`);
  await expect(page.getByTestId('visual-panel'), `/visual/${id} should show the Visual`).toBeVisible({ timeout: wait(20_000) });
  await expect(page.locator('.vis-entity'), `the Visual should read the design's entity «${entity}»`).toHaveText(entity, { timeout: wait(20_000) });
}

/** The widgets on the canvas (each has its component id). */
export const widgets = (page: Page) => page.getByTestId('visual-canvas').locator('.kviz-widget[data-component-id]');

/** The widget whose component id is `id`. */
export const widget = (page: Page, id: string) => page.getByTestId('visual-canvas').locator(`.kviz-widget[data-component-id="${id}"]`);

/** Picks `item` (a test id) in the Visual's ⋯ menu. */
export async function visualMenu(page: Page, item: string) {
  await page.getByTestId('visual-more-toggle').click();
  await page.getByTestId(item).click();
}

/** Opens the run options (speed, pauses at a tick) from ⋯ and waits until the drawer holds the focus. */
export async function openRunOptions(page: Page) {
  await visualMenu(page, 'visual-run-options-open');
  await expect.poll(() => page.evaluate(() =>
    document.querySelector('[data-testid="visual-run-options"]')?.contains(document.activeElement) ?? false),
  { message: 'the run options should open and take the focus (Esc closes them then)' }).toBe(true);
}

/** Closes the run options with Esc. */
export async function closeRunOptions(page: Page) {
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('visual-run-options'), 'Esc should close the run options').not.toHaveClass(/is-open/);
}

/** The tick the Visual shows (the panel's data-tick). */
export async function shownTick(page: Page): Promise<number> {
  return Number(await page.getByTestId('visual-panel').getAttribute('data-tick'));
}

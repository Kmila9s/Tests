import * as fs from 'fs';
import * as path from 'path';
import type { Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { readState, dataRoot } from '../../../fixtures/funcServer';
import { HALF_ADDER, designReady, newEditor, pickFpga } from '../../../helpers/funcEditor';

/**
 * UI2-G2 (P21) · the board in the editor, as a «Board» view (user decision 2026-12-22): the board's blocks library
 * added to the project, a pin map made and checked live against the built design, a map changed outside Kmila checked
 * again and marked, and — without a board on this machine — a connection that fails says where and why. Building the
 * .kbit waits for HW6, so its button is off with its reason.
 */

function projectFolder(name: string): string {
  const root = path.join(dataRoot(readState().home), 'Projects');
  const folder = fs.readdirSync(root).find((d) => d.startsWith(name.replace(/-/g, '_')));
  expect(folder, `a folder of «${name}» under ${root}: ${fs.readdirSync(root).join(', ')}`).toBeDefined();
  return path.join(root, folder!);
}

/** Opens the Board view; skips when this Kmila.Web was built without KmilaHardware beside it (no view then). */
async function openBoard(page: Page) {
  const tab = page.getByTestId('view-board');
  test.skip(!(await tab.isVisible({ timeout: wait(5_000) }).catch(() => false)), 'this Kmila.Web has no board support (built without KmilaHardware)');
  await tab.click();
  await expect(page.getByTestId('board-view'), 'the Board view shows').toBeVisible({ timeout: wait(10_000) });
}

const binding = (page: Page, port: string) => page.locator(`[data-testid="board-binding"][data-port="${port}"] select`);

test('the board view adds the blocks library, makes a pin map and checks it live; a map changed outside is checked again', async ({ page }) => {
  const ctx = await designReady(page, 'g2-board');
  await openBoard(page);

  await page.getByTestId('board-library-add').click();
  await expect(page.getByTestId('board-library-present'), 'the project now has kmila_hw').toBeVisible({ timeout: wait(10_000) });
  const folder = projectFolder(ctx.name);
  for (const file of ['kmila_hw.vhd', 'kmila_hw_models.vhd'])
  {
    expect(fs.existsSync(path.join(folder, file)), `«${file}» is written in the project folder`).toBe(true);
    await expect(page.locator('.file-row__name', { hasText: file }), `and «${file}» is listed with the project's files`).toBeVisible({ timeout: wait(10_000) });
  }

  const build = page.getByTestId('board-map-build');
  await expect(build, 'before a build the view offers to build the design').toBeVisible({ timeout: wait(10_000) });
  await build.click();
  await expect(page.getByTestId('board-map-needs-build'), 'once built, the map can be checked').toBeHidden({ timeout: wait(30_000) });

  await page.getByTestId('board-map-board').selectOption('esp32-devkitc');
  await page.getByTestId('board-map-new').click();
  await expect(page.getByTestId('board-map-editor'), 'the new map opens').toBeVisible({ timeout: wait(10_000) });
  for (const port of ['a', 'b', 's', 'c'])
    await expect(page.locator(`[data-testid="board-binding"][data-port="${port}"]`), `port ${port} has a row`).toBeVisible();
  const problems = page.getByTestId('board-map-problems');
  await expect(problems, 'a map with no pins says what is missing').toBeVisible({ timeout: wait(10_000) });
  await expect(problems, 'and names the ports').toContainText('a');

  const pins: Record<string, string> = { a: 'GPIO4', b: 'GPIO5', s: 'GPIO18', c: 'GPIO19' };
  for (const [port, pin] of Object.entries(pins)) await binding(page, port).selectOption(pin);
  await expect(page.getByTestId('board-map-ok'), 'the map fits once every port has a pin')
    .toBeVisible({ timeout: wait(10_000) });
  const mapFile = path.join(folder, 'half_adder-esp32-devkitc.json');
  expect(JSON.parse(fs.readFileSync(mapFile, 'utf8')).bindings.map((b: any) => b.pin), 'the pins are saved in the map file').toEqual(['GPIO4', 'GPIO5', 'GPIO18', 'GPIO19']);

  // Outside Kmila (an agent, another editor) GPIO6 — the module's flash — goes on a port: checked again, and said why.
  const edited = JSON.parse(fs.readFileSync(mapFile, 'utf8'));
  edited.bindings[0].pin = 'GPIO6';
  fs.writeFileSync(mapFile, JSON.stringify(edited, null, 2));
  await page.evaluate(() => window.dispatchEvent(new Event('focus')));
  await expect(page.getByTestId('board-map-pick'), 'the map is marked as changed outside Kmila').toContainText('·', { timeout: wait(15_000) });
  await expect(problems, 'the change outside is checked again: GPIO6 is the flash').toContainText('GPIO6', { timeout: wait(15_000) });

  await expect(page.getByTestId('board-build'), 'building the .kbit waits for HW6').toBeDisabled();
});

test('without a board, connecting says where it failed and why', async ({ page }) => {
  await designReady(page, 'g2-noboard');
  await openBoard(page);
  await page.getByTestId('board-address').fill('/dev/kmila-no-such-port');
  await page.getByTestId('board-connect').click();
  const error = page.getByTestId('board-error');
  await expect(error, 'the failure is shown').toBeVisible({ timeout: wait(20_000) });
  await expect(error, 'naming the address').toContainText('kmila-no-such-port');
});

test('@movil on the phone the Board view fits the screen and its buttons are in reach', async ({ page }) => {
  // On the phone the files are a drawer: write the design into the open main.vhd, as c11 does.
  const ctx = await newEditor(page, 'g2-movil');
  await page.keyboard.press('Escape');
  await expect.poll(() => ctx.monaco.getValue(), { message: 'main.vhd should open with its scaffold', timeout: wait(15_000) })
    .toContain('Empty scaffold');
  await ctx.monaco.setValue(HALF_ADDER);
  await ctx.monaco.saveWithShortcut();
  await pickFpga(page, ctx);
  await openBoard(page);
  const view = page.getByTestId('board-view');
  const width = page.viewportSize()!.width;
  const box = await view.boundingBox();
  expect(box && box.x >= 0 && box.x + box.width <= width + 1, `the view fits in ${width} px: ${JSON.stringify(box)}`).toBe(true);
  for (const id of ['board-library-add', 'board-map-new', 'board-connect']) {
    const b = await page.getByTestId(id).boundingBox();
    expect(b && b.height >= 43, `«${id}» is at least 44 px tall to touch: ${JSON.stringify(b)}`).toBe(true);
  }
});

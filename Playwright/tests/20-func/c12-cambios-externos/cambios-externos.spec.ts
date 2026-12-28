import * as fs from 'fs';
import * as path from 'path';
import type { Page } from '@playwright/test';
import { test, expect, wait } from '../../../fixtures/func';
import { readState, dataRoot } from '../../../fixtures/funcServer';
import { HALF_ADDER, designReady } from '../../../helpers/funcEditor';
import { slowConnection } from '../../../helpers/slowConnection';

/**
 * UI2-F1 · changes outside Kmila (user decision 2026-12-21): like git, a file that differs between the disk and
 * Kmila is shown and nothing is applied until the user picks a version, so Kmila never drops a change made by
 * an agent or another editor, nor the other way round. Here «outside» is this test writing the project folder.
 */

const EDIT = '-- edited outside Kmila (an agent)\n';

function projectFolder(name: string): string {
  const root = path.join(dataRoot(readState().home), 'Projects');
  const folder = fs.readdirSync(root).find((d) => d.startsWith(name.replace(/-/g, '_')));
  expect(folder, `a folder of «${name}» under ${root}: ${fs.readdirSync(root).join(', ')}`).toBeDefined();
  return path.join(root, folder!);
}

/** What the browser does when the user comes back to the window: the editor checks the folder again. */
async function backToWindow(page: Page) {
  await page.evaluate(() => window.dispatchEvent(new Event('focus')));
}

async function openReview(page: Page) {
  const banner = page.getByTestId('external-banner');
  await expect(banner, 'the editor should say that files changed outside Kmila').toBeVisible({ timeout: wait(15_000) });
  await page.getByTestId('external-review').click();
  await expect(page.getByTestId('external-changes-drawer'), 'Review should open the list of changes').toBeVisible({ timeout: wait(5_000) });
}

const change = (page: Page, file: string) => page.locator(`[data-testid="external-change"][data-path="${file}"]`);

test('a file changed outside Kmila is shown with its diff, and «Use the disk\'s» puts it in the editor', async ({ page }) => {
  const ctx = await designReady(page, 'f1-out');
  const onDisk = path.join(projectFolder(ctx.name), ctx.file);
  const agent = EDIT + HALF_ADDER;
  fs.writeFileSync(onDisk, agent);
  await backToWindow(page);

  await openReview(page);
  const item = change(page, ctx.file);
  await expect(item, `«${ctx.file}» should be listed as changed outside`).toHaveAttribute('data-state', 'ChangedOutside');
  await expect(item.getByTestId('external-diff'), 'its diff should show').toBeVisible({ timeout: wait(10_000) });
  expect(fs.readFileSync(onDisk, 'utf8'), 'nothing is applied before the user chooses').toBe(agent);

  await item.getByTestId('external-use-disk').click();
  await expect(page.getByTestId('external-banner'), 'once chosen, nothing is left to decide').toBeHidden({ timeout: wait(10_000) });
  await expect.poll(() => ctx.monaco.getValue(), { message: 'the editor should show the disk\'s version', timeout: wait(10_000) }).toBe(agent);
  await expect(page.locator('.editor-tab.is-active'), 'the disk\'s version is the saved one: the tab is not dirty').not.toHaveClass(/is-dirty/);
  expect(fs.readFileSync(onDisk, 'utf8'), 'using the disk\'s version does not rewrite it').toBe(agent);
});

test('a save never writes over a change made outside, and «Keep Kmila\'s» writes it on purpose', async ({ page }) => {
  const ctx = await designReady(page, 'f1-conflict');
  const onDisk = path.join(projectFolder(ctx.name), ctx.file);
  const mine = '-- edited in Kmila\n' + HALF_ADDER;
  await ctx.monaco.setValue(mine);
  await expect(page.getByTestId('editor-save'), 'the edit is unsaved').toBeVisible({ timeout: wait(5_000) });
  const agent = EDIT + HALF_ADDER;
  fs.writeFileSync(onDisk, agent);

  await ctx.monaco.saveWithShortcut();
  const drawer = page.getByTestId('external-changes-drawer');
  await expect(drawer, 'the save should stop and show the change instead').toBeVisible({ timeout: wait(15_000) });
  const item = change(page, ctx.file);
  await expect(item, 'both changed: a conflict').toHaveAttribute('data-state', 'Conflict');
  expect(fs.readFileSync(onDisk, 'utf8'), 'the save must not write over the agent\'s edit').toBe(agent);

  await item.getByTestId('external-keep-kmila').click();
  await expect(page.getByTestId('external-banner'), 'nothing left to decide').toBeHidden({ timeout: wait(10_000) });
  expect(fs.readFileSync(onDisk, 'utf8'), '«Keep Kmila\'s» writes Kmila\'s text').toBe(mine);
  await expect(page.locator('.editor-tab.is-active'), 'and the tab is saved').not.toHaveClass(/is-dirty/);
});

test('a file deleted outside Kmila asks before coming back, and a file added outside asks before joining', async ({ page }) => {
  const ctx = await designReady(page, 'f1-files');
  const folder = projectFolder(ctx.name);
  const onDisk = path.join(folder, ctx.file);
  fs.rmSync(onDisk);
  const added = 'tb_agent.vhd';
  fs.writeFileSync(path.join(folder, added), '-- a testbench an agent wrote\n');
  await backToWindow(page);

  await openReview(page);
  await expect(change(page, ctx.file), `«${ctx.file}» was deleted outside`).toHaveAttribute('data-state', 'DeletedOutside');
  await expect(change(page, added), `«${added}» was added outside`).toHaveAttribute('data-state', 'NewOutside');
  expect(fs.existsSync(onDisk), 'a deleted file does not come back by itself').toBe(false);

  await change(page, ctx.file).locator('.ext-item__head').click();
  await change(page, ctx.file).getByTestId('external-restore').click();
  await expect(change(page, ctx.file), 'restored: no longer listed').toHaveCount(0, { timeout: wait(10_000) });
  expect(fs.readFileSync(onDisk, 'utf8'), 'restoring writes Kmila\'s last save').toBe(HALF_ADDER);

  await change(page, added).locator('.ext-item__head').click();
  await change(page, added).getByTestId('external-add').click();
  await expect(page.getByTestId('external-banner'), 'nothing left to decide').toBeHidden({ timeout: wait(10_000) });
  await page.keyboard.press('Escape');
  await expect(page.locator('.file-row__name', { hasText: added }), `«${added}» joins the project`).toBeVisible({ timeout: wait(10_000) });
});

// The project is set up at desktop size (the phone keeps the file tree in a drawer); the review is done at 390×844.
test('a change outside Kmila can be reviewed and taken at phone size', async ({ page }) => {
  const ctx = await designReady(page, 'f1-phone');
  await page.setViewportSize({ width: 390, height: 844 });
  const onDisk = path.join(projectFolder(ctx.name), ctx.file);
  const agent = EDIT + HALF_ADDER;
  fs.writeFileSync(onDisk, agent);
  await backToWindow(page);

  await openReview(page);
  const item = change(page, ctx.file);
  await expect(item.getByTestId('external-diff'), 'the diff fits the phone').toBeVisible({ timeout: wait(10_000) });
  const use = item.getByTestId('external-use-disk');
  await use.scrollIntoViewIfNeeded();
  await use.click();
  await expect(page.getByTestId('external-banner'), 'nothing left to decide').toBeHidden({ timeout: wait(10_000) });
});

// KDiffEditor (2026-12-25, user decision): BlazorMonaco's diff editor awaits the browser before it creates the
// editor, like the code editor (KCodeEditor, c03 salir.spec). Moving from one change to the next disposes the first
// diff; done before Monaco created it, the ObjectDisposedException used to end the circuit. The fixture fails the test
// on any browser error, and the server log budget on any unexpected warning, so the rounds check both.
test('moving between two changes while their diffs open keeps the App answering', async ({ page }) => {
  const ctx = await designReady(page, 'f1-quick');
  // The second file is only created: saving it from the editor too would add a second save racing the write below.
  const second = await ctx.editor.files.createFile('hb', 'vhdl');
  const folder = projectFolder(ctx.name);
  const created = fs.readFileSync(path.join(folder, second), 'utf8');
  await expect.poll(() => fs.readFileSync(path.join(folder, ctx.file), 'utf8'), { message: `«${ctx.file}» saved on disk before it is changed outside`, timeout: wait(10_000) })
    .toBe(HALF_ADDER);
  fs.writeFileSync(path.join(folder, ctx.file), EDIT + HALF_ADDER);
  fs.writeFileSync(path.join(folder, second), EDIT + created);
  await backToWindow(page);

  await openReview(page);
  const heads = [ctx.file, second].map((file) => change(page, file).locator('.ext-item__head'));
  for (let round = 1; round <= 12; round++)
    for (const head of heads) await head.click();

  const item = change(page, ctx.file);
  await heads[0].click();
  await expect(item.getByTestId('external-diff'), 'after the rounds, a diff still opens: the App answers')
    .toBeVisible({ timeout: wait(10_000) });
  await item.getByTestId('external-use-disk').click();
  await expect(change(page, ctx.file), 'and still takes a choice: the change leaves the list').toHaveCount(0, { timeout: wait(10_000) });
});

// 2026-12-28, found by the second run of the gate: the diff left while its texts were on their way to Monaco. The
// server then showed them in an editor already disposed («InstantiationService has been disposed») and the circuit
// ended. On a slow connection each step of opening a diff takes two messages, so the pauses below leave it at every one.
test('a diff left at any step of its opening leaves nothing behind in the browser', async ({ page }) => {
  await slowConnection(page, 60);
  const ctx = await designReady(page, 'f1-left');
  const second = await ctx.editor.files.createFile('hb', 'vhdl');
  const folder = projectFolder(ctx.name);
  const created = fs.readFileSync(path.join(folder, second), 'utf8');
  await expect.poll(() => fs.readFileSync(path.join(folder, ctx.file), 'utf8'), { message: `«${ctx.file}» saved on disk before it is changed outside`, timeout: wait(10_000) })
    .toBe(HALF_ADDER);
  fs.writeFileSync(path.join(folder, ctx.file), EDIT + HALF_ADDER);
  fs.writeFileSync(path.join(folder, second), EDIT + created);
  await backToWindow(page);

  await openReview(page);
  const heads = [ctx.file, second].map((file) => change(page, file).locator('.ext-item__head'));
  for (let step = 0; step < 16; step++) {
    await heads[step % 2].click({ timeout: wait(10_000) });
    await page.waitForTimeout(step * 60);
  }

  // A diff editor holds two code editors, which Monaco drops from getEditors() when it is disposed. Its getDiffEditors()
  // and BlazorMonaco's own list keep the disposed ones too, so they say nothing here.
  const left = () => page.evaluate(() => {
    type Monaco = { editor: { getModels(): { uri: { toString(): string } }[]; getEditors(): { getContainerDomNode(): HTMLElement }[] } };
    const { editor } = (window as unknown as { monaco: Monaco }).monaco;
    return {
      texts: editor.getModels().filter((m) => m.uri.toString().startsWith('kmila-ext:')).length,
      sides: editor.getEditors().filter((e) => e.getContainerDomNode().closest('.ext-diff')).length,
    };
  });
  await expect(change(page, second).getByTestId('external-diff'), 'the last diff opens: the App answers').toBeVisible({ timeout: wait(10_000) });
  await expect.poll(left, { message: 'only the open diff stays in Monaco: its two texts and its two sides', timeout: wait(10_000) }).toEqual({ texts: 2, sides: 2 });
  // Each choice takes its change off the list, and the other one opens its diff.
  for (const file of [second, ctx.file]) {
    await change(page, file).getByTestId('external-use-disk').click({ timeout: wait(10_000) });
    await expect(change(page, file), `«${file}» leaves the list with its choice`).toHaveCount(0, { timeout: wait(10_000) });
  }
  await expect.poll(left, { message: 'with nothing left to decide, nothing of the review stays in Monaco', timeout: wait(10_000) }).toEqual({ texts: 0, sides: 0 });
});

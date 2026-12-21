import * as fs from 'fs';
import * as path from 'path';
import { test, expect, wait } from '../../../fixtures/func';
import { readState, dataRoot } from '../../../fixtures/funcServer';
import { ConfirmDialog } from '../../../pageobjects/ConfirmDialog';
import { RunBar } from '../../../pageobjects/RunBar';
import { HALF_ADDER, COUNTER, mod, newEditor, designReady, simulate, pickFpga, EditorCtx } from '../../../helpers/funcEditor';

/**
 * UI2-C3 · the editor: files and folders the existing 03-editor/files spec does not reach (move to a
 * folder, a Markdown file's preview), the tabs (split, closing one with unsaved changes), the
 * keyboard shortcuts (⌘/Ctrl S, B, T and F5) and what survives a reload. Advanced mode: the
 * shortcuts and the output panel are the same in Simple, but the output tab is Advanced only.
 */
test.use({ mode: 'advanced' });

test('⌘S saves the open file and the text survives a reload', async ({ page }) => {
  const { editor, monaco } = await newEditor(page, 'c3-save');
  const file = await editor.files.createFile('ha', 'vhdl');
  await editor.files.openFile(file);
  await monaco.waitForReady();
  await monaco.setValue(HALF_ADDER);
  const save = page.getByTestId('editor-save');
  await expect(save, 'an edit should show the save button (unsaved changes)').toBeVisible({ timeout: wait(5_000) });
  await expect(page.locator('.editor-tab.is-active'), 'the tab should be marked dirty').toHaveClass(/is-dirty/);

  await monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyS`);
  await expect(save, '⌘S should save (the save button goes away)').toBeHidden({ timeout: wait(5_000) });
  await expect(page.locator('.editor-tab.is-active'), 'a saved tab is not dirty').not.toHaveClass(/is-dirty/);

  await page.reload();
  await editor.waitForReady();
  await editor.openDockTab('Files');
  await editor.files.openFile(file);
  await monaco.waitForReady();
  expect((await monaco.getValue()).trim(), 'the saved text should come back after a reload').toBe(HALF_ADDER.trim());
});

test('closing a tab with unsaved changes asks first: cancel keeps the edit, confirm drops it', async ({ page }) => {
  const { editor, monaco } = await newEditor(page, 'c3-close');
  const file = await editor.files.createFile('notes', 'txt');
  await editor.files.openFile(file);
  await monaco.waitForReady();
  await monaco.setValue('draft that is not saved');
  const tab = page.locator('.editor-tab', { hasText: file });
  await expect(tab).toHaveClass(/is-dirty/);

  const dialog = new ConfirmDialog(page);
  await tab.locator('.editor-tab__close').click();
  await expect(dialog.root, 'closing a dirty tab should ask').toBeVisible();
  await dialog.cancelSecondary.click();
  await expect(tab, 'cancel should keep the tab').toBeVisible();
  expect(await monaco.getValue(), 'cancel should keep the unsaved text').toBe('draft that is not saved');

  await tab.locator('.editor-tab__close').click();
  await dialog.confirmDanger.click();
  await expect(tab, 'confirm should close the tab').toHaveCount(0);
  await editor.files.openFile(file);
  await monaco.waitForReady();
  expect(await monaco.getValue(), 'the dropped edit should not have been saved').not.toContain('draft that is not saved');
});

test('⌘T splits the editor in two panes; a Markdown file shows its preview', async ({ page }) => {
  const { editor, monaco } = await newEditor(page, 'c3-split');
  const md = await editor.files.createFile('apuntes', 'md');
  await editor.files.openFile(md);
  await monaco.waitForReady();
  await monaco.setValue('# Título de prueba\n\nUn **párrafo**.');
  const preview = page.locator('.editor-markdown');
  await expect(preview.locator('h1'), 'the preview should render the heading').toHaveText('Título de prueba');
  await expect(preview.locator('strong')).toHaveText('párrafo');

  await monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyT`);
  await expect(page.locator('.ed-panes'), '⌘T should split the editor').toHaveClass(/is-split/);
  await expect(page.locator('.editor-pane'), 'a split editor has two panes').toHaveCount(2);
});

test('a file moves into a folder from its ⋯ menu', async ({ page }) => {
  const { editor } = await newEditor(page, 'c3-move');
  const file = await editor.files.createFile('moved', 'txt');
  await editor.files.createFolder('docs');
  await editor.files.openFileKebab(file);
  const move = editor.files.menuPanel.locator('.file-row__menu-item', { hasText: 'docs' });
  await expect(move, 'the menu should offer the folder as a destination').toBeVisible();
  await move.dispatchEvent('click');
  // The tree is one flat list indented by depth: a file inside «docs» is one level in (1rem).
  const row = editor.files.fileRowByName(file);
  await expect(row, 'the moved file should still be listed').toBeVisible({ timeout: wait(10_000) });
  await expect(row, 'the file should now be inside «docs» (indented one level)').toHaveAttribute('style', /padding-inline-start:\s*1rem/);
});

/**
 * Writes `line` as line 11 (the `c <=` assignment), saves, presses ⌘B and returns the first error of the
 * Problems tab (its text and where). What Output says about the check is its own test below (M6/P11).
 */
async function checkWithLine11(ctx: EditorCtx, page: import('@playwright/test').Page, line: string) {
  await ctx.monaco.setValue(HALF_ADDER.replace('  c <= a and b;', line));
  await ctx.monaco.saveWithShortcut();
  await ctx.monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyB`);
  await new RunBar(page).waitForBuildIdle();
  await page.getByTestId('timeline-tab-problems').click();
  const error = page.locator('[data-testid="problems-list"] .ed-problems__item.is-error').first();
  await expect(error, `after ⌘B with «${line.trim()}» the Problems tab should list an error`).toBeVisible({ timeout: wait(15_000) });
  return { error, text: (await error.innerText()).replace(/\s+/g, ' ').trim() };
}

test('⌘B checks the syntax and F5 simulates; a syntax error points at its line', async ({ page }) => {
  const ctx = await designReady(page, 'c3-keys');
  await ctx.monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyB`);
  await ctx.editor.openDockTab('Output');
  await ctx.output.waitForSuccess();
  await simulate(page, ctx, 's');

  // An operand with no operator: Kmila and GHDL both refuse it (11:10).
  const { error, text } = await checkWithLine11(ctx, page, '  c <= a nand2 b;');
  expect(text, `the error should say where it is, the file and line 11: «${text}»`).toMatch(/ha\.vhdl?.*\b11\b/);
  await expect.poll(async () => (await ctx.monaco.getMarkers()).filter((m) => m.severity === 8).map((m) => m.startLineNumber),
    { message: 'Monaco should underline the line of the error (11)' }).toContain(11);
  await error.click();
  await expect.poll(() => page.evaluate(() => (window as any).monaco?.editor?.getEditors?.()[0]?.getPosition()?.lineNumber),
    { message: 'clicking the problem should move the cursor to line 11' }).toBe(11);
});

test('an incomplete expression is a syntax error at its line', async ({ page }) => {
  // `c <= a and ;` used to pass the check (GHDL: 11:14 primary expression expected): M5 in the engine's queue, P10 in the UI's.
  const ctx = await designReady(page, 'c3-m5');
  const { text } = await checkWithLine11(ctx, page, '  c <= a and ;');
  expect(text, `the error should point at line 11: «${text}»`).toMatch(/ha\.vhdl?.*\b11\b/);
});

test('⌘B reports a failed check when Problems has errors', async ({ page }) => {
  // The user decided on 2026-12-11 that a syntax check with errors fails (rule 26: validations reject like GHDL; a run
  // stays permissive): M6 in the engine's queue (DesignResult.CheckErrors), P11 in the UI's.
  const ctx = await designReady(page, 'c3-m6');
  await checkWithLine11(ctx, page, '  c <= a nand2 b;');
  await ctx.editor.openDockTab('Output');
  await expect(ctx.output.rows.last(), 'with an error in Problems the check should end as a failure in Output')
    .toHaveClass(/output-row--danger/, { timeout: wait(10_000) });
});

// UI2-B8 (P8): a `use` of a unit the library does not have is a problem at that `use` (file, line and column), with
// GHDL's reason and the nearest unit. Repro: Documentacion/handoffs/repros_ui/M1_numerstd.vhd (line 3).
test('a use of an unknown unit is a problem at its line, naming the nearest unit', async ({ page }) => {
  const ctx = await designReady(page, 'c3-m1', 'm1', HALF_ADDER.replace('use ieee.std_logic_1164.all;', 'use ieee.std_logic_1164.all;\nuse ieee.NUMERSTD.all;'));
  await ctx.monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyB`);
  await new RunBar(page).waitForBuildIdle();
  await page.getByTestId('timeline-tab-problems').click();
  const error = page.locator('[data-testid="problems-list"] .ed-problems__item.is-error').first();
  await expect(error, 'Problems should list the unknown unit').toBeVisible({ timeout: wait(15_000) });
  const text = (await error.innerText()).replace(/\s+/g, ' ').trim();
  expect(text, `it should say which unit and where: «${text}»`).toMatch(/numerstd/i);
  expect(text, `at the use, line 3 of m1: «${text}»`).toMatch(/m1\.vhdl?:3\b|\b3:\d+/);
  expect(text, `and the unit meant: «${text}»`).toMatch(/numeric_std/);
});

test.describe('Simple', () => {
  test.use({ mode: 'simple' });

  test('the saved code of the project\'s own main.vhd is what runs, and a run does not put the old code back (UI2-C11 fix)', async ({ page }) => {
    const ctx = await newEditor(page, 'c3-main');
    // main.vhd loads after Monaco is ready: writing before it shows would be overwritten by the load.
    await expect.poll(() => ctx.monaco.getValue(), { message: 'main.vhd should open with its scaffold', timeout: wait(15_000) })
      .toContain('Empty scaffold');
    await ctx.monaco.setValue(HALF_ADDER);
    await expect(page.getByTestId('editor-save'), 'the edit should mark main.vhd as changed').toBeVisible({ timeout: wait(5_000) });
    await ctx.monaco.saveWithShortcut();
    await expect(page.getByTestId('editor-save'), 'main.vhd should be saved').toBeHidden({ timeout: wait(5_000) });
    await pickFpga(page, ctx);
    await simulate(page, ctx, 's');

    const root = path.join(dataRoot(readState().home), 'Projects');
    const folder = fs.readdirSync(root).find((d) => d.startsWith(ctx.name.replace(/-/g, '_')));
    expect(folder, `a folder of «${ctx.name}» under ${root}: ${fs.readdirSync(root).join(', ')}`).toBeDefined();
    expect(fs.readFileSync(path.join(root, folder!, 'main.vhd'), 'utf8'), 'after the run, main.vhd on disk is the saved code')
      .toBe(HALF_ADDER);
    await page.reload();
    await ctx.monaco.waitForReady();
    await expect.poll(() => ctx.monaco.getValue(), { message: 'after a reload the editor shows the saved code', timeout: wait(15_000) })
      .toBe(HALF_ADDER);
  });
});

// UI2-E2: the Blocks view turned any open file into VHDL (a .kviz canvas, a text file), and opening another
// file while it showed wrote the blocks of the first one into it.
test.describe('Blocks only for HDL files', () => {
  test('a file that is not HDL turns the editor back to Code, offers no Blocks and stays as it was', async ({ page }) => {
    const ctx = await designReady(page, 'e2-txt');
    const notes = await ctx.editor.files.createFile('notes', 'txt');
    await ctx.editor.files.openFile(notes);
    await ctx.monaco.waitForReady();
    const text = 'not VHDL: notes about the half adder\n';
    await ctx.monaco.setValue(text);
    await ctx.monaco.saveWithShortcut();
    await expect(page.getByTestId('editor-save'), `«${notes}» should be saved`).toBeHidden({ timeout: wait(5_000) });

    await ctx.editor.files.openFile(ctx.file);
    await page.getByTestId('view-blocks').click();
    await expect(page.getByTestId('view-blocks'), 'a VHDL file opens in Blocks').toHaveAttribute('aria-selected', 'true');
    await ctx.editor.files.openFile(notes);
    await expect(page.getByTestId('view-code'), `opening «${notes}» should turn the editor back to Code`).toHaveAttribute('aria-selected', 'true', { timeout: wait(10_000) });
    const blocks = page.getByTestId('view-blocks');
    await expect(blocks, `Blocks is shown but not offered for «${notes}»`).toHaveAttribute('aria-disabled', 'true');
    await expect(blocks, 'and says why').toHaveAttribute('title', /VHDL/);
    await blocks.click({ force: true });
    await expect(page.getByTestId('view-code'), 'a click on the disabled Blocks changes nothing').toHaveAttribute('aria-selected', 'true');

    await expect.poll(() => ctx.monaco.getValue(), { message: `«${notes}» should keep its text in the editor` }).toBe(text);
    await expect(page.locator('.editor-tab.is-active'), `«${notes}» should have no unsaved changes`).not.toHaveClass(/is-dirty/);
    const root = path.join(dataRoot(readState().home), 'Projects');
    const folder = fs.readdirSync(root).find((d) => d.startsWith(ctx.name.replace(/-/g, '_')));
    expect(folder, `a folder of «${ctx.name}» under ${root}: ${fs.readdirSync(root).join(', ')}`).toBeDefined();
    expect(fs.readFileSync(path.join(root, folder!, notes), 'utf8'), `«${notes}» on disk should be what was saved, not HDL`).toBe(text);
  });

  test('opening another VHDL file in Blocks shows its own blocks and writes nothing into it', async ({ page }) => {
    const ctx = await designReady(page, 'e2-two');
    const cnt = await ctx.editor.files.createFile('cnt', 'vhdl');
    await ctx.editor.files.openFile(cnt);
    await ctx.monaco.waitForReady();
    await ctx.monaco.setValue(COUNTER);
    await ctx.monaco.saveWithShortcut();
    await expect(page.getByTestId('editor-save'), `«${cnt}» should be saved`).toBeHidden({ timeout: wait(5_000) });

    await ctx.editor.files.openFile(ctx.file);
    await page.getByTestId('view-blocks').click();
    await expect(page.getByTestId('view-blocks')).toHaveAttribute('aria-selected', 'true');
    // A click on its row: the page object's openFile waits for Monaco, hidden while Blocks shows.
    await ctx.editor.files.fileRowByName(cnt).locator('.file-row__name').click();
    await expect(page.locator('.editor-tab.is-active'), `«${cnt}» should become the active tab`).toContainText(cnt);
    await expect(page.getByTestId('view-blocks'), `«${cnt}» is VHDL: Blocks stays`).toHaveAttribute('aria-selected', 'true');
    await page.getByTestId('view-code').click();
    await expect.poll(() => ctx.monaco.getValue(), { message: `back in Code, «${cnt}» should still be the counter, not the half adder` })
      .toMatch(/entity\s+cnt\b/i);
    expect(await ctx.monaco.getValue(), `«${cnt}» should not hold the half adder`).not.toMatch(/entity\s+half_adder\b/i);
    await ctx.editor.files.openFile(ctx.file);
    await expect.poll(() => ctx.monaco.getValue(), { message: `«${ctx.file}» should still be the half adder` }).toMatch(/entity\s+half_adder\b/i);
  });
});

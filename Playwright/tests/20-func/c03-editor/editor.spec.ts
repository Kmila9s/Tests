import { test, expect, unique } from '../../../fixtures/func';
import { ProjectsPage } from '../../../pageobjects/ProjectsPage';
import { EditorPage } from '../../../pageobjects/EditorPage';
import { Monaco } from '../../../pageobjects/Monaco';
import { ConfirmDialog } from '../../../pageobjects/ConfirmDialog';
import { RunBar } from '../../../pageobjects/RunBar';
import { OutputPanel } from '../../../pageobjects/OutputPanel';

/**
 * UI2-C3 · the editor: files and folders the existing 03-editor/files spec does not reach (move to a
 * folder, a Markdown file's preview), the tabs (split, closing one with unsaved changes), the
 * keyboard shortcuts (⌘/Ctrl S, B, T and F5) and what survives a reload. Advanced mode: the
 * shortcuts and the output panel are the same in Simple, but the output tab is Advanced only.
 */
test.use({ mode: 'advanced' });

const HALF_ADDER = `library ieee;
use ieee.std_logic_1164.all;

entity half_adder is
  port (a, b : in std_logic; s, c : out std_logic);
end entity;

architecture rtl of half_adder is
begin
  s <= a xor b;
  c <= a and b;
end architecture;
`;

async function newEditor(page: import('@playwright/test').Page, prefix: string) {
  const projects = new ProjectsPage(page);
  const name = unique(prefix);
  await projects.createProject(name);
  await projects.openProject(name);
  const editor = new EditorPage(page);
  await editor.waitForReady();
  await editor.openDockTab('Files');
  return { name, editor, monaco: new Monaco(page) };
}

const mod = process.platform === 'darwin' ? 'Meta' : 'Control';

test('⌘S saves the open file and the text survives a reload', async ({ page }) => {
  const { editor, monaco } = await newEditor(page, 'c3-save');
  const file = await editor.files.createFile('ha', 'vhdl');
  await editor.files.openFile(file);
  await monaco.waitForReady();
  await monaco.setValue(HALF_ADDER);
  const save = page.getByTestId('editor-save');
  await expect(save, 'an edit should show the save button (unsaved changes)').toBeVisible({ timeout: 5_000 });
  await expect(page.locator('.editor-tab.is-active'), 'the tab should be marked dirty').toHaveClass(/is-dirty/);

  await monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyS`);
  await expect(save, '⌘S should save (the save button goes away)').toBeHidden({ timeout: 5_000 });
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
  await expect(row, 'the moved file should still be listed').toBeVisible({ timeout: 10_000 });
  await expect(row, 'the file should now be inside «docs» (indented one level)').toHaveAttribute('style', /padding-inline-start:\s*1rem/);
});

/** A project with the half adder saved in `ha.vhdl`, an FPGA and the editor focused. */
async function halfAdderReady(page: import('@playwright/test').Page, prefix: string) {
  const ctx = await newEditor(page, prefix);
  const file = await ctx.editor.files.createFile('ha', 'vhdl');
  await ctx.editor.files.openFile(file);
  await ctx.monaco.waitForReady();
  await ctx.monaco.setValue(HALF_ADDER);
  await ctx.monaco.saveWithShortcut();
  await new RunBar(page).pickFirstFpga();
  return { ...ctx, output: new OutputPanel(page) };
}

/**
 * Writes `line` as line 11 (the `c <=` assignment), saves, presses ⌘B and returns the first error of the
 * Problems tab (its text and where). The Output tab is not read: there «Revisar sintaxis» can say
 * «Build succeeded» with an error in Problems (ProgramBuilder.BuildAsync is true unless the load throws);
 * whether that is intended is asked to the user (plan UI2-C, «Ajustes»).
 */
async function checkWithLine11(ctx: Awaited<ReturnType<typeof halfAdderReady>>, page: import('@playwright/test').Page, line: string) {
  await ctx.monaco.setValue(HALF_ADDER.replace('  c <= a and b;', line));
  await ctx.monaco.saveWithShortcut();
  await ctx.monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyB`);
  await new RunBar(page).waitForBuildIdle();
  await page.getByTestId('timeline-tab-problems').click();
  const error = page.locator('[data-testid="problems-list"] .ed-problems__item.is-error').first();
  await expect(error, `after ⌘B with «${line.trim()}» the Problems tab should list an error`).toBeVisible({ timeout: 15_000 });
  return { error, text: (await error.innerText()).replace(/\s+/g, ' ').trim() };
}

test('⌘B checks the syntax and F5 simulates; a syntax error points at its line', async ({ page }) => {
  const ctx = await halfAdderReady(page, 'c3-keys');
  await ctx.monaco.focusEditor();
  await page.keyboard.press(`${mod}+KeyB`);
  await ctx.editor.openDockTab('Output');
  await ctx.output.waitForSuccess();

  await ctx.monaco.focusEditor();
  await page.keyboard.press('F5');
  await ctx.editor.openDockTab('Waveforms');
  await expect(page.locator('[data-testid="wave-label"][title="s"]'), 'after F5 the waves should list the ports').toBeVisible({ timeout: 60_000 });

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
  // Engine fault, queued as M5 in Documentacion/handoffs/planes/PENDIENTES_MOTOR_desde_la_UI.md: `c <= a and ;`
  // passes the check (GHDL: 11:14 primary expression expected). Remove test.fail() when M5 is done.
  test.fail(true, 'M5 (PENDIENTES_MOTOR_desde_la_UI.md): an incomplete expression passes the syntax check');
  const ctx = await halfAdderReady(page, 'c3-m5');
  const { text } = await checkWithLine11(ctx, page, '  c <= a and ;');
  expect(text, `the error should point at line 11: «${text}»`).toMatch(/ha\.vhdl?.*\b11\b/);
});

test('⌘B reports a failed check when Problems has errors', async ({ page }) => {
  // Engine fault, queued as M6 in Documentacion/handoffs/planes/PENDIENTES_MOTOR_desde_la_UI.md. The user decided on
  // 2026-12-11 that a syntax check with errors fails (rule 26: validations reject like GHDL; a run stays
  // permissive). Today ProgramBuilder.BuildAsync is true unless the load throws. Remove test.fail() when M6 is done.
  test.fail(true, 'M6 (PENDIENTES_MOTOR_desde_la_UI.md): «Revisar sintaxis» says it succeeded with an error in Problems');
  const ctx = await halfAdderReady(page, 'c3-m6');
  await checkWithLine11(ctx, page, '  c <= a nand2 b;');
  await ctx.editor.openDockTab('Output');
  await expect(ctx.output.rows.last(), 'with an error in Problems the check should end as a failure in Output')
    .toHaveClass(/output-row--danger/, { timeout: 10_000 });
});

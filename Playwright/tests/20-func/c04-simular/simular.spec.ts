import * as fs from 'fs';
import * as path from 'path';
import { test, expect, downloadOf, wait } from '../../../fixtures/func';
import { designReady, simulate, pickFpga, EditorCtx, COUNTER, HALF_ADDER } from '../../../helpers/funcEditor';
import { EditorPage } from '../../../pageobjects/EditorPage';
import { Monaco } from '../../../pageobjects/Monaco';
import { RunBar } from '../../../pageobjects/RunBar';
import { OutputPanel } from '../../../pageobjects/OutputPanel';
import { Page } from '@playwright/test';

/**
 * UI2-C4 · compiling and simulating: the inspector's simulation settings, the output log (export,
 * clear), pausing and stopping a run from the timeline and from the rail, the saved runs (pin, rename,
 * export, import, compare, delete) and the Simple problems chip. Advanced, except the Simple test.
 */
test.use({ mode: 'advanced' });

/** A control of the rail's run popover, opening the popover when it is closed (it stays open after a click). */
async function railAction(page: Page, action: 'pause' | 'resume' | 'stop') {
  const button = page.getByTestId(`rail-run-${action}`);
  if (!(await button.isVisible())) await page.getByTestId('rail-run').click();
  await button.click();
}

async function openSimForm(page: Page, ctx: EditorCtx) {
  await ctx.run.openSimSettings();
  await expect(page.getByTestId('sim-settings')).toBeVisible();
}

/** The last «Simulation starting · …» line of the output log. */
async function lastStart(page: Page, ctx: EditorCtx): Promise<string> {
  await ctx.editor.openDockTab('Output');
  const rows = await ctx.output.rows.allInnerTexts();
  const starts = rows.filter((r) => /Simulation starting|Iniciando simulación/.test(r));
  if (starts.length === 0) throw new Error(`no «Simulation starting» line in the output log; it has: ${JSON.stringify(rows)}`);
  return starts[starts.length - 1].replace(/\s+/g, ' ');
}

test('the duration, its unit and the clock are what the run uses; the clock goes back to the FPGA default', async ({ page }) => {
  const ctx = await designReady(page, 'c4-settings', 'cnt', COUNTER);
  await openSimForm(page, ctx);
  const clock = page.getByTestId('sim-settings-clock');
  const fpgaClock = await clock.inputValue();

  await page.getByTestId('sim-settings-time').fill('250');
  await page.getByTestId('sim-settings-time').press('Tab');
  await page.getByTestId('sim-settings-scale').selectOption('NS');
  await clock.fill('100');
  await clock.press('Tab');
  await expect(clock, 'a clock other than the FPGA default is marked custom').toHaveAttribute('data-custom', 'true');

  await simulate(page, ctx, 'q');
  expect(await lastStart(page, ctx), 'the run should take the duration and unit of the form').toMatch(/250 NS/);

  await page.getByTestId('sim-settings-clock-reset').click();
  await expect(clock, 'reset should put back the FPGA default clock').toHaveValue(fpgaClock);
  await expect(clock).toHaveAttribute('data-custom', 'false');

  // The settings belong to the session (SimulationParameters); «Saved configurations» keeps them.
});

test('an edit after a run is what the next run simulates (UI2-C11 fix: F5 ran the design compiled before the edit)', async ({ page }) => {
  const ctx = await designReady(page, 'c4-edit');
  await simulate(page, ctx, 's');
  await ctx.monaco.setValue(HALF_ADDER.replaceAll('s <=', 'sum <=').replace('s, c : out', 'sum, c : out'));
  await expect(page.getByTestId('editor-save'), 'the edit should mark the file as changed').toBeVisible({ timeout: wait(5_000) });
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), 'the edit should be saved').toBeHidden({ timeout: wait(5_000) });
  await simulate(page, ctx, 'sum');
  await expect(page.locator('[data-testid="wave-label"][title="s"]'), 'the port renamed by the edit should be gone from the waves').toHaveCount(0);
});

test('the output log exports as a .log file with its lines and clears', async ({ page }) => {
  const ctx = await designReady(page, 'c4-log');
  await simulate(page, ctx, 's');
  await ctx.editor.openDockTab('Output');
  const lines = await ctx.output.rows.count();
  expect(lines, 'a run should leave lines in the log').toBeGreaterThan(2);

  const file = await downloadOf(page, () => page.getByTestId('output-export').click(), 'output log export');
  expect(file.name, 'the log should download as a .log file').toMatch(/\.log$/);
  expect(file.text, 'the exported log should hold the run\'s lines').toMatch(/Simulation completed|Simulación completada/);

  await page.getByTestId('output-clear').click();
  await expect(ctx.output.rows, 'clear should empty the log').toHaveCount(0);
});

test('a long run pauses and resumes from the timeline and the rail, and stops from the rail', async ({ page }) => {
  const ctx = await designReady(page, 'c4-pause', 'cnt', COUNTER);
  await openSimForm(page, ctx);
  await page.getByTestId('sim-settings-time').fill('500');
  await page.getByTestId('sim-settings-time').press('Tab');
  await page.getByTestId('sim-settings-scale').selectOption('MS');

  await ctx.monaco.focusEditor();
  await page.keyboard.press('F5');
  const pause = page.getByTestId('timeline-pause');
  await expect(pause, 'a running signal run shows its pause button').toBeVisible({ timeout: wait(30_000) });
  await pause.click();
  await expect(page.getByTestId('rail-run'), 'the rail should show the run as paused').toHaveClass(/is-paused/);
  const progress = page.getByTestId('timeline-progress');
  const held = await progress.innerText();
  await page.waitForTimeout(wait(1_500));
  const after = await progress.innerText();
  if (after !== held) {
    await ctx.editor.openDockTab('Output');
    const log = (await ctx.output.rows.allInnerTexts()).map((r) => r.replace(/\s+/g, ' '));
    expect(after, `a paused run should stay paused (was «${held}»); the output log says: ${JSON.stringify(log)}`).toBe(held);
  }

  await railAction(page, 'resume');
  await expect(page.getByTestId('rail-run'), 'resume from the rail should clear the paused state').not.toHaveClass(/is-paused/);

  await railAction(page, 'stop');
  await expect(page.getByTestId('rail-run'), 'stop should end the run').toHaveCount(0, { timeout: wait(15_000) });
  await expect(page.locator('[data-testid="editor-run"].is-running'), 'the Simulate button should be back').toHaveCount(0);
});

test('saved runs: pin, rename, export, import, compare and delete', async ({ page }) => {
  const ctx = await designReady(page, 'c4-runs', 'cnt', COUNTER);
  await openSimForm(page, ctx);
  await page.getByTestId('sim-settings-scale').selectOption('NS');
  for (const t of ['100', '200']) {
    await page.getByTestId('sim-settings-time').fill(t);
    await page.getByTestId('sim-settings-time').press('Tab');
    await simulate(page, ctx, 'q');
  }

  const picker = page.getByTestId('timeline-runs');
  await picker.click();
  const runs = page.locator('li[data-testid^="run-"]');
  await expect.poll(() => runs.count(), { message: 'each run should be saved in the picker' }).toBeGreaterThanOrEqual(2);
  const first = runs.first();

  await first.getByTestId('run-pin').click();
  await expect(first, 'pin should mark the run').toHaveClass(/is-pinned/);

  await first.getByTestId('run-rename').click();
  await page.getByTestId('run-rename-input').fill('C4 renombrada');
  await page.getByTestId('run-rename-save').click();
  await expect(runs.filter({ hasText: 'C4 renombrada' }), 'the run should show its new name').toHaveCount(1);

  const renamed = runs.filter({ hasText: 'C4 renombrada' });
  const file = await downloadOf(page, () => renamed.getByTestId('run-export').click(), 'run export');
  expect(file.name, 'a run exports as JSON').toMatch(/\.json$/);
  const saved = path.join(test.info().outputDir, file.name);
  fs.mkdirSync(path.dirname(saved), { recursive: true });
  fs.writeFileSync(saved, file.bytes);

  const before = await runs.count();
  await page.getByTestId('runs-import').setInputFiles(saved);
  await expect.poll(() => runs.count(), { message: 'importing the exported run should add it' }).toBe(before + 1);

  await runs.nth(0).getByTestId('run-select').check();
  await runs.nth(1).getByTestId('run-select').check();
  await page.getByTestId('runs-compare').click();
  await expect(page.locator('[data-testid="wave-label"]').first(), 'a comparison shows the waves of both runs').toBeVisible();

  await picker.click();
  await expect(runs.first(), 'the picker should list the runs again').toBeVisible();
  const count = await runs.count();
  const last = runs.last();
  await last.getByTestId('run-delete').click();
  await expect(last, 'delete asks first, in the run\'s own row').toContainText(/Delete|Eliminar/);
  await last.getByTestId('run-delete-cancel').click();
  await expect.poll(() => runs.count(), { message: '«Go back» keeps the run' }).toBe(count);
  await runs.last().getByTestId('run-delete').click();
  await runs.last().getByTestId('run-delete-confirm').click();
  await expect.poll(() => runs.count(), { message: 'delete should remove the run' }).toBe(count - 1);
});

test.describe('Simple', () => {
  test.use({ mode: 'simple' });

  test('the problems chip says what and where, and takes the cursor to the line', async ({ page }) => {
    const ctx = await designReady(page, 'c4-chip');
    await ctx.monaco.setValue((await ctx.monaco.getValue()).replace('  c <= a and b;', '  c <= a nand2 b;'));
    await ctx.monaco.saveWithShortcut();
    await ctx.monaco.focusEditor();
    await page.keyboard.press('F5');
    const chip = page.getByTestId('timeline-problems-chip');
    await expect(chip, 'Simple shows the problems as a chip in the timeline').toBeVisible({ timeout: wait(30_000) });
    await expect(chip, 'the chip names the file and line').toContainText(/ha\.vhdl?.*\b11\b/);
    await chip.click();
    await expect.poll(() => page.evaluate(() => (window as any).monaco?.editor?.getEditors?.()[0]?.getPosition()?.lineNumber),
      { message: 'the chip should put the cursor on line 11' }).toBe(11);
  });
});

test('an example opens in testbench mode with its testbench and runs it', async ({ page }) => {
  await page.goto('/projects');
  await page.getByTestId('projects-examples').click();
  await page.locator('[data-testid="projects-examples-drawer"].is-open button.examples-gallery-card[data-example-id="traffic"]').click();
  await expect(page, 'opening the example creates its project').toHaveURL(/\/editor\/.+/, { timeout: wait(15_000) });
  const editor = new EditorPage(page);
  await editor.waitForReady();
  const ctx = { editor, monaco: new Monaco(page), run: new RunBar(page), output: new OutputPanel(page), name: 'traffic' };
  await pickFpga(page, ctx);
  await simulate(page, ctx, 'clk');
  // An example opens in testbench mode with its testbench chosen (ExampleProjectFactory → SetProjectTestbenchAsync);
  // the stimuli section lists it once the design is built.
  await expect(page.getByTestId('stimuli-testbench'), 'the stimuli should be the example\'s testbench').toHaveValue('traffic_light_tb.vhd');
  await ctx.editor.openDockTab('Output');
  await expect(ctx.output.dangerRows, 'the author\'s testbench should run without errors').toHaveCount(0);
});

// UI2-B7 (P7): a testbench that does not load is a failed compilation with its problems, not a simulation error.
// Fixtures: Tests/Unit/Kmila.Shared.Tests/Fixtures/V327/m2_and2.vhd and m2_tb_bad.vhd (instance of an and3 that does not
// exist; GHDL 6: tb_bad.vhd:9:21).
test('a testbench that does not load says where, as a failed compilation', async ({ page }) => {
  const fixtures = path.join(__dirname, '../../../../Unit/Kmila.Shared.Tests/Fixtures/V327');
  const ctx = await designReady(page, 'c4-tbbad', 'and2', fs.readFileSync(path.join(fixtures, 'm2_and2.vhd'), 'utf8'));
  const tb = await ctx.editor.files.createFile('tb_bad', 'vhdl');
  await ctx.editor.files.openFile(tb);
  await ctx.monaco.waitForReady();
  await ctx.monaco.setValue(fs.readFileSync(path.join(fixtures, 'm2_tb_bad.vhd'), 'utf8'));
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), `«${tb}» should be saved`).toBeHidden({ timeout: wait(5_000) });

  // The stimuli (in the inspector) list the testbench mode once a design is built.
  await ctx.editor.files.openFile('and2.vhdl');
  await ctx.run.build();
  await ctx.run.waitForBuildIdle();
  await page.getByTestId('stimuli-mode-testbench').click();
  await page.getByTestId('stimuli-testbench').selectOption(tb);
  await ctx.run.runBtn.click();
  await ctx.run.waitForBuildIdle();

  await ctx.editor.openDockTab('Output');
  const last = ctx.output.dangerRows.last();
  await expect(last, 'the failure should be in Output').toBeVisible({ timeout: wait(20_000) });
  const text = (await last.innerText()).replace(/\s+/g, ' ');
  expect(text, `a testbench that does not load is a failed compilation, not a simulation error: «${text}»`).toMatch(/Build failed|Compilación fallida/);
  expect(text, `it names the missing unit and where: «${text}»`).toMatch(/and3/);
  expect(text, `and the testbench's line 9: «${text}»`).toMatch(/tb_bad\.vhdl?:9\b/);
  await page.getByTestId('timeline-tab-problems').click();
  await expect(page.locator('[data-testid="problems-list"] .ed-problems__item.is-error').filter({ hasText: 'and3' }),
    'Problems should list the failure').toHaveCount(1, { timeout: wait(10_000) });
});

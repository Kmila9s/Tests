import { Page } from '@playwright/test';
import { expect, unique, wait } from '../fixtures/func';
import { ProjectsPage } from '../pageobjects/ProjectsPage';
import { EditorPage } from '../pageobjects/EditorPage';
import { Monaco } from '../pageobjects/Monaco';
import { RunBar } from '../pageobjects/RunBar';
import { OutputPanel } from '../pageobjects/OutputPanel';

/** UI2-C · what the functional tests of the editor share: a project open in the editor, a design saved in it. */

/** ⌘ on macOS, Ctrl elsewhere: the editor's shortcuts take either (kmila-shared-head.js). */
export const mod = process.platform === 'darwin' ? 'Meta' : 'Control';

/** The half adder the tests write (line 11 is `c <= a and b;`). */
export const HALF_ADDER = `library ieee;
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

/** A clocked counter: long runs to pause and stop, and runs that differ with the duration. */
export const COUNTER = `library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity cnt is
  port (clk : in std_logic; q : out unsigned(7 downto 0));
end entity;

architecture rtl of cnt is
  signal r : unsigned(7 downto 0) := (others => '0');
begin
  process (clk) begin
    if rising_edge(clk) then r <= r + 1; end if;
  end process;
  q <= r;
end architecture;
`;

/** A new empty project, open in the editor with its files shown. */
export async function newEditor(page: Page, prefix: string) {
  const projects = new ProjectsPage(page);
  const name = unique(prefix);
  await projects.createProject(name);
  await projects.openProject(name);
  const editor = new EditorPage(page);
  // EditorPage.waitForReady switches to Advanced (what the older specs need); a Simple test keeps its mode.
  if ((await page.evaluate(() => localStorage.getItem('kmila-ui-mode'))) === 'advanced') await editor.waitForReady();
  else await expect(editor.root, 'the editor should open').toBeVisible({ timeout: wait(15_000) });
  await showFiles(page, editor);
  return { name, editor, monaco: new Monaco(page), run: new RunBar(page), output: new OutputPanel(page) };
}

export type EditorCtx = Awaited<ReturnType<typeof newEditor>>;

/**
 * Shows the editor's files. EditorPage.openDockTab looks once and clicks the button that shows them when they
 * are not drawn yet, but from 64em that button is hidden: wait until the files or the button are on show.
 */
export async function showFiles(page: Page, editor: EditorPage) {
  const toggle = page.getByTestId('editor-tree-toggle');
  await expect.poll(async () => (await editor.files.root.isVisible()) || (await toggle.isVisible()),
    { message: 'the editor should show its files, or the button that shows them', timeout: wait(15_000) }).toBe(true);
  await editor.openDockTab('Files');
}

/** A new project with `source` saved as `fileName`, open and active, and an FPGA chosen. */
export async function designReady(page: Page, prefix: string, fileName = 'ha', source = HALF_ADDER) {
  const ctx = await newEditor(page, prefix);
  const file = await ctx.editor.files.createFile(fileName, 'vhdl');
  await ctx.editor.files.openFile(file);
  await ctx.monaco.waitForReady();
  await ctx.monaco.setValue(source);
  // Seen first: on a slow connection «Save» has not shown yet, and «hidden» below would pass before the save (2026-12-28).
  await expect(page.getByTestId('editor-save'), `the edit should mark «${file}» as changed`).toBeVisible({ timeout: wait(5_000) });
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), `«${file}» should be saved`).toBeHidden({ timeout: wait(5_000) });
  await pickFpga(page, ctx);
  return { ...ctx, file };
}

const isAdvanced = (page: Page) => page.evaluate(() => localStorage.getItem('kmila-ui-mode') === 'advanced');

/** Chooses the first FPGA if none is: in the inspector (Advanced) or from the top bar's chip (Simple). */
export async function pickFpga(page: Page, ctx: EditorCtx) {
  if (await isAdvanced(page)) return ctx.run.pickFirstFpga();
  await page.getByTestId('editor-sim-chip').click();
  const chip = page.getByTestId('sim-settings-fpga');
  await expect(chip, 'the chip should open the simulation settings').toBeVisible();
  if (await chip.evaluate((el) => el.classList.contains('is-missing'))) {
    await chip.click();
    await expect(ctx.run.fpgaDrawer).toBeVisible({ timeout: wait(10_000) });
    await ctx.run.fpgaOptions.first().click();
    await expect(ctx.run.fpgaDrawer).toBeHidden({ timeout: wait(10_000) });
  }
  await page.keyboard.press('Escape');
}

const COMPLETED = /Simulation completed|Simulación completada/;

/**
 * Runs the open design (F5) and waits until it ends and the waves list `signal`. In Advanced the end is
 * the new «Simulation completed» line of the log (the waves of an earlier run are already there).
 */
export async function simulate(page: Page, ctx: EditorCtx, signal: string) {
  const advanced = await isAdvanced(page);
  let before = 0;
  if (advanced) {
    await ctx.editor.openDockTab('Output');
    before = (await ctx.output.rows.allInnerTexts()).filter((r) => COMPLETED.test(r)).length;
  }
  await ctx.monaco.focusEditor();
  await page.keyboard.press('F5');
  if (advanced) {
    await expect.poll(async () => (await ctx.output.rows.allInnerTexts()).filter((r) => COMPLETED.test(r)).length,
      { message: 'the run should end with a new «Simulation completed» line', timeout: wait(60_000) }).toBe(before + 1);
    await ctx.editor.openDockTab('Waveforms');
  }
  await expect(page.locator(`[data-testid="wave-label"][title="${signal}"]`),
    `after F5 the waves should list «${signal}»`).toBeVisible({ timeout: wait(60_000) });
  // The labels show while the run still streams (Simple has no log line to wait for): wait for its end too, so
  // what follows sees the finished run (user decision 2026-12-21, UI2-F1).
  await expect(ctx.run.stopBtn, `the run of «${signal}» should end (the Run button stops showing Stop)`)
    .toHaveCount(0, { timeout: wait(60_000) });
}


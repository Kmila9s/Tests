import * as fs from 'fs';
import * as path from 'path';
import { Page } from '@playwright/test';
import { test, expect, downloadOf, wait, waitText } from '../../../fixtures/func';
import { readState, dataRoot, restartServer } from '../../../fixtures/funcServer';
import { newEditor, pickFpga, EditorCtx } from '../../../helpers/funcEditor';
import { engineVcd, readVcd, vcdDifferences } from '../../../helpers/engineVcd';
import { ProjectsPage } from '../../../pageobjects/ProjectsPage';
import { EditorPage } from '../../../pageobjects/EditorPage';
import { Monaco } from '../../../pageobjects/Monaco';
import { RunBar } from '../../../pageobjects/RunBar';
import { OutputPanel } from '../../../pageobjects/OutputPanel';

/**
 * UI2-C10 · integration, end to end against the engine and across screens:
 *   I1 what the App shows is what the engine simulates (the viewer's VCD against `kmila sim` on the same files);
 *   I3 a project bundle goes out and comes back identical;
 *   I4 what was saved survives a server restart;
 *   I5 every example opens, builds and runs without errors.
 * I2 (practice end to end) is c08: the reference solutions are PracticeValidator's own files.
 * I1 needs the CLI built in Release (helpers/engineVcd.ts says how).
 */
test.describe.configure({ mode: 'serial' });
test.use({ mode: 'advanced' });

/** The project's folder on the instance's disk: the newest one that holds `file`. */
function projectDir(file: string): string {
  const root = path.join(dataRoot(readState().home), 'Projects');
  const dirs = fs.readdirSync(root).map((d) => path.join(root, d))
    .filter((d) => fs.existsSync(path.join(d, file)))
    .sort((a, b) => fs.statSync(b).mtimeMs - fs.statSync(a).mtimeMs);
  if (dirs.length === 0) throw new Error(`no project folder under ${root} holds «${file}»: ${fs.readdirSync(root).join(', ')}`);
  return dirs[0];
}

async function writeFile(page: Page, ctx: EditorCtx, name: string, source: string) {
  const file = await ctx.editor.files.createFile(name, 'vhdl');
  await ctx.editor.files.openFile(file);
  await ctx.monaco.waitForReady();
  await ctx.monaco.setValue(source);
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), `«${file}» should be saved`).toBeHidden({ timeout: wait(5_000) });
  return file;
}

/** Runs the active file for `ns` nanoseconds and waits for the waves. */
async function runFor(page: Page, ctx: EditorCtx, ns: number, signal: string) {
  await ctx.run.openSimSettings();
  await page.getByTestId('sim-settings-time').fill(String(ns));
  await page.getByTestId('sim-settings-time').press('Tab');
  await page.getByTestId('sim-settings-scale').selectOption('NS');
  await ctx.editor.openDockTab('Output');
  const done = /Simulation completed|Simulación completada/;
  const before = (await ctx.output.rows.allInnerTexts()).filter((r) => done.test(r)).length;
  await ctx.monaco.focusEditor();
  await page.keyboard.press('F5');
  await expect.poll(async () => (await ctx.output.rows.allInnerTexts()).filter((r) => done.test(r)).length,
    { message: 'the run should end with «Simulation completed»', timeout: wait(60_000) }).toBe(before + 1);
  await ctx.editor.openDockTab('Waveforms');
  await expect(page.locator(`[data-testid="wave-label"][title="${signal}"]`), `the waves should list «${signal}»`).toBeVisible({ timeout: wait(30_000) });
}

/** The App's VCD against the engine's, for the files of the project, up to `ns`. */
async function compareWithEngine(page: Page, top: string, others: string[], ns: number) {
  const app = await downloadOf(page, () => page.getByTestId('wave-export-vcd').click(), 'the viewer\'s VCD');
  const dir = projectDir(top);
  const engine = engineVcd(dir, top, others, `${ns}ns`);
  // Both files are kept next to the test's results, so a difference can be read whole.
  fs.writeFileSync(test.info().outputPath(`app-${top}.vcd`), app.text);
  fs.writeFileSync(test.info().outputPath(`engine-${top}.vcd`), engine);
  const appWaves = readVcd(app.text, `App ${app.name}`);
  const changes = [...appWaves.values()].reduce((n, c) => n + c.length, 0);
  expect(changes, `the App's VCD of ${top} should have signals that change (${[...appWaves.keys()].join(', ')})`).toBeGreaterThan(appWaves.size);
  const diffs = vcdDifferences(appWaves, readVcd(engine, `kmila sim ${top}`), BigInt(ns) * 1_000_000n);
  expect(diffs, `the App's waves of ${top} should be the engine's (${dir}):\n${diffs.join('\n')}`).toEqual([]);
}

const HA = `library ieee;
use ieee.std_logic_1164.all;
entity ha is
  port (a, b : in std_logic; s, c : out std_logic);
end entity;
architecture rtl of ha is
begin
  s <= a xor b;
  c <= a and b;
end architecture;
`;

const HA_TB = `library ieee;
use ieee.std_logic_1164.all;
entity ha_tb is
end entity;
architecture sim of ha_tb is
  signal a, b, s, c : std_logic := '0';
begin
  dut : entity work.ha port map (a => a, b => b, s => s, c => c);
  process
  begin
    a <= '0'; b <= '1'; wait for 10 ns;
    a <= '1'; b <= '0'; wait for 10 ns;
    a <= '1'; b <= '1'; wait for 10 ns;
    a <= '0'; b <= '0'; wait;
  end process;
end architecture;
`;

const COUNTER_TB = `library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
entity cnt_tb is
end entity;
architecture sim of cnt_tb is
  signal clk, rst : std_logic := '0';
  signal q : unsigned(3 downto 0) := (others => '0');
  signal done : boolean := false;
begin
  clk <= not clk after 5 ns when not done else '0';
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then q <= (others => '0'); else q <= q + 1; end if;
    end if;
  end process;
  process
  begin
    rst <= '1'; wait for 12 ns;
    rst <= '0'; wait for 150 ns;
    done <= true; wait;
  end process;
end architecture;
`;

const PS_STEPS = `library ieee;
use ieee.std_logic_1164.all;
entity ps_steps is
end entity;
architecture sim of ps_steps is
  signal a : std_logic := '0';
  signal b : std_logic_vector(3 downto 0) := "0000";
  signal n : integer := 0;
begin
  process
  begin
    wait for 1 ns;
    a <= '1' after 3 ps;
    b <= "0101" after 250 ps;
    wait for 2 ns;
    a <= '0';
    n <= 7 after 500 ps;
    wait for 2 ns;
    a <= '1' after 100 ps, '0' after 600 ps;
    wait;
  end process;
end architecture;
`;

// M9 (PENDIENTES_MOTOR_desde_la_UI.md), fixed in v3.2.8: «Run active file» simulated the testbench without
// elaborating its instance, so the DUT's outputs never changed.
test('I1 · a testbench in its own file, run as the active file: the App\'s waves are the engine\'s', async ({ page }) => {
  const ctx = await newEditor(page, 'c10-ha');
  const ha = await writeFile(page, ctx, 'ha', HA);
  const tb = await writeFile(page, ctx, 'ha_tb', HA_TB);
  await pickFpga(page, ctx);
  await runFor(page, ctx, 60, 's');
  await compareWithEngine(page, tb, [ha], 60);
});

test('I1 · the same design run in testbench mode: the App\'s waves are the engine\'s', async ({ page }) => {
  const ctx = await newEditor(page, 'c10-hatb');
  const ha = await writeFile(page, ctx, 'ha', HA);
  const tb = await writeFile(page, ctx, 'ha_tb', HA_TB);
  await pickFpga(page, ctx);
  await ctx.editor.files.openFile(ha);
  await ctx.run.build();
  await ctx.run.waitForBuildIdle();
  await page.getByTestId('stimuli-mode-testbench').click();
  await page.getByTestId('stimuli-testbench').selectOption(tb);
  await runFor(page, ctx, 60, 's');
  await compareWithEngine(page, tb, [ha], 60);
});

test('I1 · a clocked counter: the App\'s waves are the engine\'s', async ({ page }) => {
  const ctx = await newEditor(page, 'c10-cnt');
  const tb = await writeFile(page, ctx, 'cnt_tb', COUNTER_TB);
  await pickFpga(page, ctx);
  await runFor(page, ctx, 200, 'q');
  await compareWithEngine(page, tb, [], 200);
});

test('I1 · instants below a nanosecond: the App\'s waves are the engine\'s, to the femtosecond', async ({ page }) => {
  const ctx = await newEditor(page, 'c10-ps');
  const top = await writeFile(page, ctx, 'ps_steps', PS_STEPS);
  await pickFpga(page, ctx);
  await runFor(page, ctx, 10, 'a');
  await compareWithEngine(page, top, [], 10);
});

test('I1 · an example (an FSM with an enumerated state and its testbench): the App\'s waves are the engine\'s', async ({ page }) => {
  await page.goto('/projects');
  await page.getByTestId('projects-examples').click();
  await page.locator('[data-testid="projects-examples-drawer"].is-open button.examples-gallery-card[data-example-id="traffic"]').click();
  await expect(page).toHaveURL(/\/editor\/.+/, { timeout: wait(15_000) });
  const editor = new EditorPage(page);
  await editor.waitForReady();
  const ctx: EditorCtx = { editor, monaco: new Monaco(page), run: new RunBar(page), output: new OutputPanel(page), name: 'traffic' };
  await pickFpga(page, ctx);
  await runFor(page, ctx, 400, 'clk');
  const dir = projectDir('traffic_light_tb.vhd');
  const others = fs.readdirSync(dir).filter((f) => /\.vhdl?$/.test(f) && f !== 'traffic_light_tb.vhd');
  await compareWithEngine(page, 'traffic_light_tb.vhd', others, 400);
});

test('I3 · a project goes out as a bundle and comes back with the same files', async ({ page }) => {
  const ctx = await newEditor(page, 'c10-bundle');
  const ha = await writeFile(page, ctx, 'ha', HA);
  await writeFile(page, ctx, 'ha_tb', HA_TB);
  const srcDir = projectDir(ha);

  await page.goto('/settings');
  await page.getByTestId('settings-bundle-project').selectOption({ label: ctx.name });
  const bundle = await downloadOf(page, () => page.getByTestId('settings-bundle-export').click(), 'the bundle');

  await page.getByTestId('settings-bundle-import-pick').locator('input[type="file"]').setInputFiles({ name: bundle.name, mimeType: 'application/json', buffer: bundle.bytes });
  const choose = page.getByTestId('settings-bundle-import').getByRole('button').filter({ hasText: /project|proyecto/i }).first();
  if (await choose.isVisible().catch(() => false)) await choose.click();
  await expect.poll(() => {
    const root = path.dirname(srcDir);
    return fs.readdirSync(root).filter((d) => d !== path.basename(srcDir) && fs.existsSync(path.join(root, d, 'ha_tb.vhdl'))).length;
  }, { message: 'importing the bundle creates a second project with the same files', timeout: wait(20_000) }).toBeGreaterThan(0);

  const root = path.dirname(srcDir);
  const copy = fs.readdirSync(root).map((d) => path.join(root, d))
    .filter((d) => d !== srcDir && fs.existsSync(path.join(d, 'ha_tb.vhdl')))
    .sort((a, b) => fs.statSync(b).mtimeMs - fs.statSync(a).mtimeMs)[0];
  for (const f of ['ha.vhdl', 'ha_tb.vhdl']) {
    const a = fs.readFileSync(path.join(srcDir, f));
    const b = fs.readFileSync(path.join(copy, f));
    expect(b.equals(a), `«${f}» should come back byte for byte (${srcDir} → ${copy})`).toBe(true);
  }
});

test('I4 · projects, files, lesson progress and settings survive a server restart', async ({ page }) => {
  const ctx = await newEditor(page, 'c10-keep');
  await writeFile(page, ctx, 'ha', HA);
  await page.goto('/learn/vhdl-basics/02-data-types');
  await page.getByTestId('lesson-complete').click();
  await expect(page.getByTestId('lesson-complete')).toHaveAttribute('aria-pressed', 'true');
  await page.goto('/settings');
  const ring = page.getByTestId('settings-ring-buffer');
  const ring0 = await ring.inputValue();
  await ring.fill(String(Number(ring0) + 7));
  await ring.blur();

  // Leave the App first: a page open on it would lose its Blazor circuit when the server stops (as a user would).
  await page.goto('about:blank');
  await restartServer();

  const projects = new ProjectsPage(page);
  await projects.goto();
  await expect(page.getByText(ctx.name).first(), 'the project is still listed').toBeVisible({ timeout: wait(20_000) });
  await projects.openProject(ctx.name);
  const editor = new EditorPage(page);
  await editor.waitForReady();
  await editor.openDockTab('Files');
  await editor.files.openFile('ha.vhdl');
  const monaco = new Monaco(page);
  await monaco.waitForReady();
  expect(await monaco.getValue(), 'and its file, as it was saved').toBe(HA);
  await page.goto('/learn/vhdl-basics/02-data-types');
  await expect(page.getByTestId('lesson-complete'), 'the lesson is still done').toHaveAttribute('aria-pressed', 'true');
  await page.getByTestId('lesson-complete').click();
  await page.goto('/settings');
  await expect(ring, 'the setting is still the one saved').toHaveValue(String(Number(ring0) + 7));
  await ring.fill(ring0);
  await ring.blur();
});

test('I5 · every example opens, builds and runs without an error', async ({ page }) => {
  test.setTimeout(wait(600_000));
  await page.goto('/projects');
  await page.getByTestId('projects-examples').click();
  const drawer = page.locator('[data-testid="projects-examples-drawer"].is-open');
  const ids = await drawer.locator('button.examples-gallery-card[data-example-id]').evaluateAll(
    (bs) => bs.map((b) => (b as HTMLElement).dataset.exampleId!));
  expect(ids.length, 'the gallery lists the examples').toBeGreaterThan(3);
  const failures: string[] = [];
  for (const id of ids) {
    await page.goto('/projects');
    await page.getByTestId('projects-examples').click();
    await drawer.locator(`button.examples-gallery-card[data-example-id="${id}"]`).click();
    await expect(page, `example «${id}» should open its project`).toHaveURL(/\/editor\/.+/, { timeout: wait(20_000) });
    const editor = new EditorPage(page);
    await editor.waitForReady();
    const ctx: EditorCtx = { editor, monaco: new Monaco(page), run: new RunBar(page), output: new OutputPanel(page), name: id };
    await pickFpga(page, ctx);
    await editor.openDockTab('Output');
    const done = /Simulation completed|Simulación completada/;
    await ctx.monaco.focusEditor().catch(() => page.locator('body').click());
    await page.keyboard.press('F5');
    const ended = await expect.poll(async () => (await ctx.output.rows.allInnerTexts()).some((r) => done.test(r)) || (await ctx.output.dangerRows.count()) > 0,
      { timeout: wait(90_000) }).toBe(true).then(() => true, () => false);
    const danger = await ctx.output.dangerRows.allInnerTexts();
    if (!ended) {
      // What it was doing: a run that never started, one still going (Stop on show) or one that ended without saying so.
      const last = (await ctx.output.rows.allInnerTexts()).slice(-3).map((r) => r.replace(/\s+/g, ' ')).join(' | ');
      failures.push(`«${id}»: the run did not end within ${waitText(90_000)}; Stop is ${await ctx.run.stopBtn.count() ? '' : 'not '}on show; last lines of the log: ${last || 'none'}`);
    }
    else if (danger.length) failures.push(`«${id}»: ${danger.map((d) => d.replace(/\s+/g, ' ')).join(' | ')}`);
    else {
      await editor.openDockTab('Waveforms');
      const rows = await page.locator('[data-testid="wave-label"]').count();
      if (rows === 0) failures.push(`«${id}»: the run ended with no signal in the waves`);
    }
    if (ended) await expect(ctx.run.stopBtn, `«${id}»: the run should stop`).toHaveCount(0, { timeout: wait(60_000) });
  }
  expect(failures, `every example should run cleanly:\n${failures.join('\n')}`).toEqual([]);
});

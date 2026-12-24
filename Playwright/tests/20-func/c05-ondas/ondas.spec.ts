import { Page } from '@playwright/test';
import { test, expect, downloadOf, wait } from '../../../fixtures/func';
import { designReady, simulate, COUNTER, HALF_ADDER, EditorCtx } from '../../../helpers/funcEditor';

/**
 * UI2-C5 · waves, circuit and design: the waveform viewer (zoom, number base, clock, hide and restore,
 * bus bits, value mode, drawing style, time breakpoint), its exports (image and VCD), the schematic
 * (modes, styles, notes, export), the flow diagram's exports, the design tree (scope, signal pick) and
 * the resources estimate following the FPGA. Advanced.
 */
test.use({ mode: 'advanced' });

const row = (page: Page, signal: string) => page.locator(`[data-testid="wave-row"][data-signal="${signal}"]`);

/** The waves' visible window, from the viewer body's data attributes. */
async function viewSpanFs(page: Page): Promise<number> {
  const body = page.locator('.waveform-viewer__body').first();
  const start = Number(await body.getAttribute('data-view-start-fs'));
  const end = Number(await body.getAttribute('data-view-end-fs'));
  return end - start;
}

/** A counter project simulated for 200 ns, with its waves shown. */
async function counterWaves(page: Page, prefix: string): Promise<EditorCtx> {
  const ctx = await designReady(page, prefix, 'cnt', COUNTER);
  await ctx.run.openSimSettings();
  await page.getByTestId('sim-settings-time').fill('200');
  await page.getByTestId('sim-settings-time').press('Tab');
  await page.getByTestId('sim-settings-scale').selectOption('NS');
  await simulate(page, ctx, 'q');
  return ctx;
}

test('the waves zoom in, out and back; the clock, a hidden signal and a bus\'s bits come and go', async ({ page }) => {
  await counterWaves(page, 'c5-view');

  const full = await viewSpanFs(page);
  await page.getByTestId('wave-zoom-in').click();
  await expect.poll(() => viewSpanFs(page), { message: `zoom in should narrow the window (was ${full} fs)` }).toBeLessThan(full);
  const zoomed = await viewSpanFs(page);
  await page.getByTestId('wave-zoom-out').click();
  await expect.poll(() => viewSpanFs(page), { message: `zoom out should widen the window (was ${zoomed} fs)` }).toBeGreaterThan(zoomed);
  await page.getByTestId('wave-zoom-in').click();
  await page.getByTestId('wave-zoom-reset').click();
  await expect.poll(() => viewSpanFs(page), { message: 'reset should show the whole run again' }).toBe(full);

  await expect(row(page, 'clk'), 'the clock is shown by default').toBeVisible();
  await page.getByTestId('wave-clock').click();
  await expect(row(page, 'clk'), 'the eye should hide the clock').toHaveCount(0);
  await page.getByTestId('wave-clock').click();
  await expect(row(page, 'clk'), 'and show it again').toBeVisible();

  await row(page, 'r').getByTestId('wave-hide').click();
  await expect(row(page, 'r'), 'a hidden signal leaves the waves').toHaveCount(0);
  const chip = page.getByTestId('wave-hidden-chip').filter({ hasText: 'r' });
  await expect(chip, 'and appears as a chip to restore').toBeVisible();
  await chip.click();
  await expect(row(page, 'r'), 'the chip restores it').toBeVisible();

  await row(page, 'q').getByTestId('wave-expand').click();
  await expect(page.getByTestId('wave-bit-row'), 'an 8-bit bus opens into 8 bit rows').toHaveCount(8);
  await expect(page.getByTestId('wave-bit-row').first(), 'MSB first').toContainText('q[7]');
  await row(page, 'q').getByTestId('wave-expand').click();
  await expect(page.getByTestId('wave-bit-row'), 'and closes').toHaveCount(0);

  // A bus starts in value mode (its value at the cursor); the toggle draws its trace instead, and back.
  const valueTrack = row(page, 'q').locator('.waveform-row__value-track');
  await expect(valueTrack, 'a bus starts showing its value').toBeVisible();
  await row(page, 'q').getByTestId('wave-mode').click();
  await expect(valueTrack, 'the toggle draws the bus\'s trace').toHaveCount(0);
  await row(page, 'q').getByTestId('wave-mode').click();
  await expect(valueTrack, 'and goes back to its value').toBeVisible();
});

test('the number base changes for all signals and for one; the drawing style switches', async ({ page }) => {
  await counterWaves(page, 'c5-radix');

  const radix = page.getByTestId('wave-radix');
  const badge = async () => (await radix.innerText()).replace(/[#\s]/g, '');
  const seen = [await badge()];
  for (let i = 0; i < 6; i++) {
    const was = seen[seen.length - 1];
    await radix.click();
    await expect.poll(badge, { message: `each click moves the global base on (it showed ${JSON.stringify(seen)})` }).not.toBe(was);
    seen.push(await badge());
  }
  expect(seen[6], `six clicks go round the six bases back to the first: ${JSON.stringify(seen)}`).toBe(seen[0]);
  expect(new Set(seen).size, `the bases it went through: ${JSON.stringify(seen)}`).toBe(6);

  // The cursor sits at the start: q is 0 there, which every base writes with a 0 (and a prefix or not).
  const value = row(page, 'q').getByTestId('wave-value');
  const before = await value.innerText();
  await value.click();
  await expect.poll(async () => value.innerText(), { message: `a click on q's value should change its base (was «${before}»)` }).not.toBe(before);

  const viewer = page.locator('.waveform-viewer').first();
  await page.getByTestId('wave-style-classic').click();
  await expect(viewer, 'the classic style should apply to the viewer').toHaveClass(/is-classic/);
  await page.getByTestId('wave-style-kmila').click();
  await expect(viewer, 'and Kmila\'s style back').not.toHaveClass(/is-classic/);
});

test('the waves export as SVG, PNG ×2 and a range, and as VCD with the run\'s signals', async ({ page }) => {
  await counterWaves(page, 'c5-export');

  const exportImage = async (setup: () => Promise<void>, what: string) => {
    await page.getByTestId('wave-export-image').click();
    await expect(page.locator('#export-format'), 'the export form should open').toBeVisible();
    await setup();
    const file = await downloadOf(page, () => page.getByTestId('wave-export-submit').click(), what);
    await expect(page.locator('#export-format'), 'the export form closes once the file is saved').toBeHidden();
    return file;
  };

  const svg = await exportImage(async () => { await page.locator('#export-format').selectOption({ index: 0 }); }, 'waves SVG');
  expect(svg.name, 'the first format is SVG').toMatch(/\.svg$/);
  expect(svg.text, 'an SVG with the counter\'s bus').toMatch(/<svg[\s\S]*q/);

  const png = await exportImage(async () => {
    await page.locator('#export-format').selectOption({ label: 'PNG' });
    await page.locator('#export-scale').selectOption({ index: 1 });
  }, 'waves PNG');
  expect(png.name).toMatch(/\.png$/);
  expect(png.bytes.subarray(1, 4).toString('latin1'), `«${png.name}» should be a PNG`).toBe('PNG');

  // A range: the form starts in the unit that fits the run (ns for 200 ns), and refuses one past its end.
  await page.getByTestId('wave-export-image').click();
  await page.locator('#export-format').selectOption({ index: 0 });
  await page.locator('label[for="export-range-custom"]').click();
  await expect(page.locator('#export-from-scale'), 'a 200 ns run is measured in ns').toHaveValue('NS');
  await page.locator('#export-from').fill('300');
  await page.locator('#export-to').fill('400');
  await page.getByTestId('wave-export-submit').click();
  await expect(page.locator('.kmila-export-form [role="alert"]'), 'a range after the run says where the run ends')
    .toContainText(/300 ns[\s\S]*200 ns/);
  await page.locator('#export-from').fill('50');
  await page.locator('#export-to').fill('100');
  const range = await downloadOf(page, () => page.getByTestId('wave-export-submit').click(), 'waves SVG of a range');
  expect(range.name, 'the file names its range').toMatch(/50ns-100ns\.svg$/);
  expect(range.text, 'a range export is a drawing too').toMatch(/<svg/);
  await expect(page.locator('#export-format')).toBeHidden();

  const vcd = await downloadOf(page, () => page.getByTestId('wave-export-vcd').click(), 'waves VCD');
  expect(vcd.name).toMatch(/\.vcd$/);
  expect(vcd.text, 'a VCD with its timescale').toContain('$timescale');
  expect(vcd.text, 'and the counter\'s bus').toMatch(/\$var\s+\S+\s+8\s+\S+\s+q\b/);
  expect(vcd.text, 'and its changes').toMatch(/#\d+/);
});

test('a time breakpoint on the waves pauses the next run there', async ({ page }) => {
  const ctx = await counterWaves(page, 'c5-tbp');
  await page.getByTestId('wave-time-bp').click();
  await expect(page.locator('.toast, .kmila-toast').filter({ hasText: /200 ns/ }).first(),
    'adding the breakpoint should say where (the end of the run)').toBeVisible();

  await ctx.run.openSimSettings();
  await page.getByTestId('sim-settings-time').fill('400');
  await page.getByTestId('sim-settings-time').press('Tab');
  await ctx.monaco.focusEditor();
  await page.keyboard.press('F5');
  await expect(page.getByTestId('rail-run'), 'the run should pause at the breakpoint').toHaveClass(/is-paused/, { timeout: wait(30_000) });
  await page.getByTestId('rail-run').click();
  await page.getByTestId('rail-run-stop').click();
  await expect(page.getByTestId('rail-run'), 'stop ends the run').toHaveCount(0, { timeout: wait(15_000) });
});

test('a time breakpoint of another session does not pause this one\'s run (UI2-C11 fix)', async ({ page, browser }) => {
  // Session A keeps a breakpoint at 200 ns with its page open.
  await counterWaves(page, 'c5-bp-a');
  await page.getByTestId('wave-time-bp').click();
  await expect(page.locator('.kmila-toast').filter({ hasText: /200 ns/ }).first(), 'A adds its breakpoint').toBeVisible();

  // Session B (another browser context, Simple) runs its own clocked design to 400 ns, past A's 200 ns.
  const other = await browser.newContext();
  try {
    const b = await other.newPage();
    const ctx = await designReady(b, 'c5-bp-b', 'cnt', COUNTER);
    await b.getByTestId('editor-sim-chip').click();
    await b.getByTestId('sim-settings-time').fill('400');
    await b.getByTestId('sim-settings-time').press('Tab');
    await b.getByTestId('sim-settings-scale').selectOption('NS');
    await b.keyboard.press('Escape');
    await simulate(b, ctx, 'q');
    await expect(b.getByTestId('rail-run'), 'B\'s run ends: A\'s breakpoint does not pause it').toHaveCount(0, { timeout: wait(30_000) });
  } finally {
    await other.close();
  }
});

test('another session\'s run does not reach this session: no log line, no waves, no end (user decision 2026-12-13)', async ({ page, browser }) => {
  // Session A has an editor open on its own design and does not run it.
  await designReady(page, 'c5-iso-a', 'cnt', COUNTER);
  await page.getByTestId('timeline-tab-output').click();
  const output = page.locator('.ed-tl__panel[data-panel="output"]');
  const before = (await output.innerText()).replace(/\s+/g, ' ');

  // Session B (another browser context) runs its design to the end.
  const other = await browser.newContext();
  try {
    const b = await other.newPage();
    const ctx = await designReady(b, 'c5-iso-b', 'cnt', COUNTER);
    await simulate(b, ctx, 'q');
    await expect(b.getByTestId('rail-run'), 'B\'s run ends').toHaveCount(0, { timeout: wait(30_000) });
  } finally {
    await other.close();
  }

  // A heard nothing of it: the engine is shared, the run layer is per session (EngineRunOwner).
  await page.waitForTimeout(wait(1_000));
  const after = (await output.innerText()).replace(/\s+/g, ' ');
  expect(after, `A's Output should not get lines of B's run; before: «${before}»; after: «${after}»`).toBe(before);
  await expect(page.locator('[data-testid="wave-row"]'), 'and A\'s waves stay empty').toHaveCount(0);
  await expect(page.getByTestId('rail-run'), 'and A never shows a run').toHaveCount(0);
});

test('the schematic changes mode and style, keeps a note, and exports', async ({ page }) => {
  await counterWaves(page, 'c5-schem');
  await page.getByTestId('view-circuit').click();
  await expect(page.getByTestId('circuit-view'), 'the Circuit view should open').toBeVisible();
  await expect(page.locator('svg.schematic-svg'), 'the schematic should draw the built design').toBeVisible({ timeout: wait(20_000) });

  const modes = page.getByTestId('schem-mode');
  const count = await modes.count();
  expect(count, 'the schematic offers more than one mode').toBeGreaterThan(1);
  for (let i = 0; i < count; i++) {
    await modes.nth(i).click();
    await expect(modes.nth(i), `mode «${await modes.nth(i).innerText()}» should become the active one`).toHaveClass(/is-active/);
    await expect(page.locator('svg.schematic-svg'), 'and still draw').toBeVisible();
  }
  await modes.first().click();

  await page.getByTestId('schem-style').click();
  const target = page.locator('[data-testid="schem-style-item"]:not(.is-active)').first();
  const style = await target.getAttribute('data-style');
  await target.click();
  await expect(page.locator('.schematic-style-select'), `the style should become «${style}»`).toHaveAttribute('data-render-mode', style!);

  await page.getByTestId('schem-note-add').click();
  await expect(page.getByTestId('schem-note-editor'), 'a new note opens its editor').toBeVisible();
  await page.getByTestId('schem-note-title').fill('nota c5');
  await page.getByTestId('schem-note-title').press('Tab');
  await page.getByTestId('schem-note-close').click();
  await expect(page.getByTestId('schem-note').filter({ hasText: 'nota c5' }), 'the note stays on the drawing').toBeVisible();

  await page.getByTestId('schem-export').click();
  const svg = await downloadOf(page, () => page.getByTestId('schem-export-submit').click(), 'schematic export');
  expect(svg.name, 'the default schematic export').toMatch(/\.(svg|png|pdf)$/);
  expect(svg.bytes.length, `«${svg.name}» should not be empty`).toBeGreaterThan(100);

  // The note is saved with the project: it is there after leaving and coming back.
  await page.getByTestId('view-editor').click();
  await page.getByTestId('view-circuit').click();
  await expect(page.getByTestId('schem-note').filter({ hasText: 'nota c5' }), 'the note should be kept').toBeVisible({ timeout: wait(20_000) });
  await page.getByTestId('schem-note').filter({ hasText: 'nota c5' }).dblclick();
  await page.getByTestId('schem-note-delete').click();
  await expect(page.getByTestId('schem-note'), 'and deleted').toHaveCount(0);
});

test('the flow diagram exports SVG, PNG and UML', async ({ page }) => {
  await counterWaves(page, 'c5-flow');
  await page.getByTestId('view-circuit').click();
  await page.getByTestId('circuit-flow').click();
  await expect(page.locator('.flow-diagram svg').first(), 'the flow diagram should draw').toBeVisible({ timeout: wait(20_000) });

  const svg = await downloadOf(page, () => page.getByTestId('flow-export-svg').click(), 'flow SVG');
  expect(svg.text, `«${svg.name}» should be an SVG`).toMatch(/<svg/);
  const png = await downloadOf(page, () => page.getByTestId('flow-export-png').click(), 'flow PNG');
  expect(png.bytes.subarray(1, 4).toString('latin1'), `«${png.name}» should be a PNG`).toBe('PNG');
  const uml = await downloadOf(page, () => page.getByTestId('flow-export-uml').click(), 'flow UML');
  expect(uml.text, `«${uml.name}» should be PlantUML naming the entity`).toMatch(/@startuml[\s\S]*cnt/);
});

test('the design tree shows the entity, flattens, picks a signal; the resources follow the FPGA', async ({ page }) => {
  const ctx = await counterWaves(page, 'c5-tree');
  await ctx.editor.openDockTab('Files');
  const tree = page.getByTestId('design-outline');
  await expect(tree.locator('[data-testid="design-entity"][data-entity="cnt"]'), 'the built entity is in the tree').toBeVisible();

  await page.getByTestId('design-scope').selectOption({ index: 2 });
  await expect(tree.locator('[data-testid="design-entity"][data-entity="cnt"]'), 'the flattened view keeps the top').toBeVisible();

  const resources = page.getByTestId('design-resources-text');
  const first = await resources.innerText();
  expect(first, 'the resources name the FPGA').toMatch(/%/);
  await ctx.run.openSimSettings();
  await ctx.run.fpgaChip.click();
  await expect(ctx.run.fpgaDrawer).toBeVisible({ timeout: wait(10_000) });
  await ctx.run.fpgaOptions.nth(1).click();
  await expect(ctx.run.fpgaDrawer).toBeHidden({ timeout: wait(10_000) });
  await expect.poll(() => resources.innerText(), { message: `another FPGA should change the estimate (was «${first}»)` }).not.toBe(first);

  const sig = tree.locator('[data-testid="design-signal"][data-signal="r"]');
  await sig.click();
  await expect(sig, 'a picked signal is marked').toHaveAttribute('aria-pressed', 'true');
  await ctx.editor.openDockTab('Waveforms');
  await expect(row(page, 'r'), 'and selected in the waves too').toHaveClass(/is-sel/);
});

// UI2-B5 (P1): «Aplanado» flattens in the design's own load, so a package of the project in another file is seen.
// Repro: Documentacion/handoffs/repros_gaps_2026-11-16/v327/ui_p1_aplanar_fuera_de_la_carga (WIDTH = 4 in my_pkg).
const P1_FILES: [string, string][] = [
  ['pkg', `library ieee;
use ieee.numeric_std.all;
package my_pkg is
  constant WIDTH : integer := 4;
  function inc(x : unsigned) return unsigned;
end package;
package body my_pkg is
  function inc(x : unsigned) return unsigned is
  begin
    return x + 1;
  end function;
end package body;
`],
  ['cnt', `library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.my_pkg.all;
entity cnt is
  port (clk : in std_logic; q : out unsigned(WIDTH-1 downto 0));
end entity;
architecture rtl of cnt is
  signal r : unsigned(WIDTH-1 downto 0) := (others => '0');
begin
  process (clk) begin
    if rising_edge(clk) then r <= inc(r); end if;
  end process;
  q <= r;
end architecture;
`],
  ['top', `library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;
use work.my_pkg.all;
entity top is
  port (clk : in std_logic; q : out unsigned(WIDTH-1 downto 0));
end entity;
architecture rtl of top is
begin
  u : entity work.cnt port map (clk => clk, q => q);
end architecture;
`],
];

test('«Aplanado» reads a package of the project from another file (its width, not a guess)', async ({ page }) => {
  const ctx = await designReady(page, 'c5-flat', ...P1_FILES[0]);
  for (const [name, source] of P1_FILES.slice(1)) {
    const file = await ctx.editor.files.createFile(name, 'vhdl');
    await ctx.editor.files.openFile(file);
    await ctx.monaco.waitForReady();
    await ctx.monaco.setValue(source);
    await ctx.monaco.saveWithShortcut();
    await expect(page.getByTestId('editor-save'), `«${file}» should be saved`).toBeHidden({ timeout: wait(5_000) });
  }
  await ctx.run.build();
  await ctx.run.waitForBuildIdle();
  const tree = page.getByTestId('design-outline');
  await expect(tree.locator('[data-testid="design-entity"][data-entity="top"]'), 'the built top is in the tree').toBeVisible({ timeout: wait(15_000) });

  await page.getByTestId('design-scope').selectOption({ index: 2 });
  await page.getByTestId('view-circuit').click();
  const svg = page.locator('svg.schematic-svg');
  await expect(svg, 'the flattened schematic should draw').toBeVisible({ timeout: wait(20_000) });
  await expect(svg, 'q is WIDTH = 4 bits from my_pkg (pkg.vhdl), read in the design\'s load').toContainText('q[3:0]');
  await expect(svg, 'not the 8 bits of a WIDTH that was not found').not.toContainText('q[7:0]');
});

// UI2-E1: Simple shows the ports only, and a testbench has none: its run showed no rows at all, only the ruler.
test.describe('Simple', () => {
  test.use({ mode: 'simple' });

  const TB = `library ieee;
use ieee.std_logic_1164.all;
entity e1_tb is
end entity;
architecture sim of e1_tb is
  signal clk : std_logic := '0';
  signal q   : std_logic := '0';
begin
  clk <= not clk after 5 ns;
  q <= '1' after 23 ns;
end architecture;
`;

  test('a testbench run (no ports) shows all its signals, and the toolbar says why', async ({ page }) => {
    const ctx = await designReady(page, 'e1-tb', 'tb', TB);
    await simulate(page, ctx, 'q');
    await expect(row(page, 'clk'), 'the testbench\'s clock should have a row in Simple').toBeVisible();
    await expect(page.getByTestId('wave-simple-all'), 'the toolbar should say that a run without ports shows all its signals').toBeVisible();
  });

  test('a design with ports still shows only its ports in Simple', async ({ page }) => {
    const ctx = await designReady(page, 'e1-ports', 'cnt', COUNTER);
    await simulate(page, ctx, 'q');
    await expect(page.getByTestId('wave-simple-all'), 'a run with ports has no «all signals» note').toHaveCount(0);
    await expect(row(page, 'r'), 'the internal counter r is not a port: no row in Simple').toHaveCount(0);
  });
});

/** Two half adders (HALF_ADDER, in its own file) under a top: the waves of each go under its instance (UI2-G1, P20 (2)). */
const PAIR = `library ieee;
use ieee.std_logic_1164.all;

entity pair is
  port (x, y : in std_logic; s0, s1 : out std_logic);
end entity;

architecture rtl of pair is
begin
  h0 : entity work.half_adder port map (a => x, b => y, s => s0, c => open);
  h1 : entity work.half_adder port map (a => y, b => x, s => s1, c => open);
end architecture;
`;

test('the waves group an instance\'s signals under its scope, with their short names, and the scope folds', async ({ page }) => {
  const ctx = await designReady(page, 'g1-scopes', 'ha', HALF_ADDER);
  const pair = await ctx.editor.files.createFile('pair', 'vhdl');
  await ctx.editor.files.openFile(pair);
  await ctx.monaco.waitForReady();
  await ctx.monaco.setValue(PAIR);
  await ctx.monaco.saveWithShortcut();
  await expect(page.getByTestId('editor-save'), `«${pair}» should be saved`).toBeHidden({ timeout: wait(5_000) });
  await simulate(page, ctx, 's0');
  const scope = page.locator('[data-testid="wave-scope"][data-scope="h0"]');
  await expect(scope, 'the instance h0 is a scope in the waves').toBeVisible({ timeout: wait(10_000) });
  await expect(page.locator('[data-testid="wave-scope"][data-scope="h1"]'), 'and so is h1').toBeVisible();
  const inner = page.locator('[data-testid="wave-label"][title="h0.s"]');
  await expect(inner, 'h0\'s own s is a row, shown by its full path on hover').toBeVisible();
  await expect(inner, 'and named s in its scope (after its direction chip), not h0__s').toHaveText(/\ss\s*$/);
  await expect(inner).not.toContainText('h0');

  await scope.getByTestId('wave-scope-toggle').click();
  await expect(inner, 'folding h0 hides its signals').toBeHidden();
  await expect(page.locator('[data-testid="wave-label"][title="h1.s"]'), 'but not h1\'s').toBeVisible();
  await scope.getByTestId('wave-scope-toggle').click();
  await expect(inner, 'unfolding shows them again').toBeVisible();
});

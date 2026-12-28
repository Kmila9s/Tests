import { test, expect, downloadOf, wait } from '../../../fixtures/func';
import { mod, pickFpga, showFiles, EditorCtx } from '../../../helpers/funcEditor';
import { lampOnVisualPage, widgets, widget, visualMenu, shownTick, openRunOptions, closeRunOptions } from '../../../helpers/funcVisual';
import { EditorPage } from '../../../pageobjects/EditorPage';
import { Monaco } from '../../../pageobjects/Monaco';
import { RunBar } from '../../../pageobjects/RunBar';
import { OutputPanel } from '../../../pageobjects/OutputPanel';

/**
 * UI2-C6 · the Visual: the palette (search, add by click, Enter or drag), the wiring of each pin to a port,
 * the autosave and its .kviz, undo and redo, a run on /visual/{id} (a switch lights an LED, the speed, a pause
 * at a tick, stop), the canvas exports, and an example's board in the editor run with F5 and paused from the
 * rail. The lamp design (`led <= sw`) gives each widget pin one port to wire.
 */

test('the palette finds widgets by name, says when nothing matches, and adds by click, Enter or a drag', async ({ page }) => {
  await lampOnVisualPage(page, 'c6-pal');
  const search = page.getByTestId('visual-palette-search');
  await search.fill('led');
  const chips = page.locator('[data-testid^="visual-palette-"][data-widget-type]');
  await expect.poll(() => chips.count(), { message: 'searching «led» should list some widgets' }).toBeGreaterThan(0);
  const found = await chips.evaluateAll((cs) => cs.map((c) => `${c.getAttribute('data-widget-type')}|${c.textContent?.trim()}`));
  expect(found.every((f) => /led/i.test(f)), `every widget listed for «led» should have it in its type or name; got ${found.join(', ')}`).toBe(true);

  await search.fill('zzzz');
  await expect(page.getByTestId('visual-palette-empty'), 'a search with no match should say so, naming what was searched').toContainText('zzzz');
  await search.fill('');

  await page.getByTestId('visual-palette-switch').click();
  await expect(widgets(page), 'a click on a palette chip should add the widget').toHaveCount(1);
  await expect(page.getByTestId('visual-inspector-widget'), 'the widget added should be selected, with its inspector open').toBeVisible();

  await page.getByTestId('visual-palette-led').focus();
  await page.keyboard.press('Enter');
  await expect(widgets(page), 'Enter on a palette chip should add the widget too').toHaveCount(2);

  await page.getByTestId('visual-palette-switch').dragTo(page.getByTestId('visual-canvas'), { targetPosition: { x: 420, y: 300 } });
  await expect(widgets(page), 'dragging a chip onto the canvas should add the widget where it lands').toHaveCount(3);
});

test('wiring a pin saves on its own to the .kviz, survives a reload, and Backspace in a pin list deletes nothing', async ({ page }) => {
  const ctx = await lampOnVisualPage(page, 'c6-wire');
  await page.getByTestId('visual-palette-switch').click();
  await page.getByTestId('visual-wire-out').selectOption('sw');
  await page.getByTestId('visual-palette-led').click();

  const state = page.getByTestId('visual-save-state');
  await page.evaluate(() => {
    const el = document.querySelector('[data-testid="visual-save-state"]')!;
    const seen: string[] = ((window as any).__kvizStates = [el.getAttribute('data-state') ?? '?']);
    new MutationObserver(() => seen.push(el.getAttribute('data-state') ?? '?')).observe(el, { attributes: true, attributeFilter: ['data-state'] });
  });
  await page.getByTestId('visual-wire-anode').selectOption('led');
  await expect(state, 'the change should be saved on its own a moment later').toHaveAttribute('data-state', 'saved', { timeout: wait(15_000) });
  const seen: string[] = await page.evaluate(() => (window as any).__kvizStates);
  expect(seen.some((s) => s === 'pending' || s === 'saving'), `the save state should go through pending or saving before saved; it went ${seen.join(' → ')}`).toBe(true);

  // Backspace in a pin's port list is editing that list, not deleting the widget (the Delete shortcut).
  await page.getByTestId('visual-wire-anode').focus();
  await page.keyboard.press('Backspace');
  // A delete goes through Blazor: give it the time it takes before checking that nothing happened.
  await page.waitForTimeout(wait(1_000));
  await expect(widgets(page), 'Backspace with the focus in a pin list should not delete the widget').toHaveCount(2);

  await page.reload();
  await expect(widgets(page), 'after a reload the canvas should have its two widgets').toHaveCount(2, { timeout: wait(20_000) });
  const led = widgets(page).and(page.locator('.kviz-led'));
  await led.click();
  await expect(page.getByTestId('visual-wire-anode'), 'after a reload the LED should still read the port led').toHaveValue('led');

  await page.getByTestId('visual-pagebar-back').click();
  await expect(page, '«Volver» should go back to the project in the editor').toHaveURL(new RegExp(`/editor/${ctx.id}$`));
  await showFiles(page, ctx.editor);
  await expect(page.locator('.file-row', { hasText: 'main.kviz' }), 'the board is saved as main.kviz beside main.vhd').toHaveCount(1);
});

test('undo and redo go back and forth with the keyboard and the buttons', async ({ page }) => {
  await lampOnVisualPage(page, 'c6-undo');
  const undo = page.getByTestId('visual-undo');
  const redo = page.getByTestId('visual-redo');
  await expect(undo, 'nothing to undo on a new board').toBeDisabled();
  await page.getByTestId('visual-palette-switch').click();
  await page.getByTestId('visual-palette-led').click();
  await expect(widgets(page)).toHaveCount(2);
  await expect(undo, 'after two additions undo is on').toBeEnabled();

  await page.getByTestId('visual-palette-led').focus();
  await page.keyboard.press(`${mod}+z`);
  await expect(widgets(page), `${mod}+Z should undo the last addition`).toHaveCount(1);
  await expect(redo, 'after an undo redo is on').toBeEnabled();
  await page.keyboard.press(`${mod}+Shift+z`);
  await expect(widgets(page), `${mod}+Shift+Z should redo it`).toHaveCount(2);

  await undo.click();
  await undo.click();
  await expect(widgets(page), 'the undo button twice should empty the board').toHaveCount(0);
  await expect(undo, 'with nothing left to undo the button is off').toBeDisabled();
  await redo.click();
  await expect(widgets(page), 'the redo button brings the first widget back').toHaveCount(1);
});

test('on /visual a run lights the LED from the switch, changes speed and stops; «Volver» goes to the editor', async ({ page }) => {
  const ctx = await lampOnVisualPage(page, 'c6-run');
  await page.getByTestId('visual-palette-switch').click();
  await page.getByTestId('visual-wire-out').selectOption('sw');
  await page.getByTestId('visual-palette-led').click();
  await page.getByTestId('visual-wire-anode').selectOption('led');
  await expect(page.getByTestId('visual-save-state')).toHaveAttribute('data-state', 'saved', { timeout: wait(15_000) });

  await page.getByTestId('visual-run').click();
  await expect(page.getByTestId('visual-transport'), 'a run shows its transport').toBeVisible({ timeout: wait(30_000) });
  await expect.poll(() => shownTick(page), { message: 'the run should advance its ticks', timeout: wait(15_000) }).toBeGreaterThan(0);
  const led = widgets(page).and(page.locator('.kviz-led'));
  await expect(led, 'the LED is off while the switch is off').not.toHaveClass(/kviz-led--on/);
  await widgets(page).and(page.locator('.kviz-switch')).click();
  await expect(led, 'turning the switch on should light the LED (led <= sw)').toHaveClass(/kviz-led--on/, { timeout: wait(10_000) });

  await visualMenu(page, 'visual-speed-fast');
  await page.getByTestId('visual-more-toggle').click();
  await expect(page.getByTestId('visual-speed-fast'), 'the speed picked is checked in the menu').toHaveAttribute('aria-checked', 'true');
  await expect(page.getByTestId('visual-speed-normal')).toHaveAttribute('aria-checked', 'false');
  await page.keyboard.press('Escape');
  await openRunOptions(page);
  await expect(page.getByTestId('visual-speed-ms'), 'Fast (8x) is 2 ms per tick').toHaveValue('2');
  await closeRunOptions(page);

  await page.getByTestId('visual-stop').click();
  await expect(page.getByTestId('visual-run'), 'stopped, the Run button is back').toBeVisible({ timeout: wait(10_000) });
  await page.getByTestId('visual-pagebar-back').click();
  await expect(page, '«Volver» should open the project in the editor').toHaveURL(new RegExp(`/editor/${ctx.id}$`));
});

test('a pause at a tick stops the run there, says so, and play goes on', async ({ page }) => {
  await lampOnVisualPage(page, 'c6-bp');
  await page.getByTestId('visual-palette-led').click();
  await page.getByTestId('visual-wire-anode').selectOption('led');

  await openRunOptions(page);
  const input = page.getByTestId('visual-bp-input');
  await input.fill('-5');
  await input.press('Tab');
  await page.getByTestId('visual-bp-add').click();
  await expect(page.getByTestId('visual-bp-error'), 'a tick below 0 is refused, naming what was typed').toContainText('-5');
  await input.fill('50');
  await input.press('Tab');
  await page.getByTestId('visual-bp-add').click();
  await expect(page.getByTestId('visual-bp-50'), 'the tick should be listed as a pause').toBeVisible();
  await expect(page.getByTestId('visual-bp-error')).toHaveCount(0);
  await closeRunOptions(page);

  await page.getByTestId('visual-run').click();
  const hit = page.getByTestId('visual-breakpoint-hit');
  await expect(hit, 'the run should pause at tick 50 and say so').toContainText('50', { timeout: wait(30_000) });
  const at = await shownTick(page);
  await page.waitForTimeout(wait(600));
  expect(await shownTick(page), 'paused, the tick should not move').toBe(at);

  await page.getByTestId('visual-transport-play').click();
  await expect.poll(() => shownTick(page), { message: 'play should go on past the pause', timeout: wait(10_000) }).toBeGreaterThan(at + 5);
  await page.getByTestId('visual-stop').click();
  await expect(page.getByTestId('visual-run')).toBeVisible({ timeout: wait(10_000) });
});

test('paused at a tick, the transport shows that tick', async ({ page }) => {
  // M8 (PENDIENTES_MOTOR_desde_la_UI.md), fixed in v3.2.8: the transport showed «Tick 49» beside «Paused at tick 50».
  await lampOnVisualPage(page, 'c6-bp-tick');
  await page.getByTestId('visual-palette-led').click();
  await openRunOptions(page);
  await page.getByTestId('visual-bp-input').fill('50');
  await page.getByTestId('visual-bp-input').press('Tab');
  await page.getByTestId('visual-bp-add').click();
  await closeRunOptions(page);
  await page.getByTestId('visual-run').click();
  await expect(page.getByTestId('visual-breakpoint-hit')).toContainText('50', { timeout: wait(30_000) });
  await expect(page.getByTestId('visual-transport-time'), 'the transport should show the tick it paused at').toHaveText(/\b50$/);
  await page.getByTestId('visual-stop').click();
});

test('the board exports as PNG, SVG and PDF named after the project', async ({ page }) => {
  const ctx = await lampOnVisualPage(page, 'c6-export');
  await page.getByTestId('visual-palette-switch').click();
  await page.getByTestId('visual-palette-led').click();
  const name = new RegExp(`^kmila-canvas-${ctx.name}-\\d{8}-\\d{6}\\.`);
  const signature: Record<string, (b: Buffer) => boolean> = {
    png: (b) => b.subarray(0, 8).equals(Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a])),
    svg: (b) => b.toString('utf8').includes('<svg'),
    pdf: (b) => b.subarray(0, 5).toString('latin1') === '%PDF-',
  };
  for (const ext of ['png', 'svg', 'pdf']) {
    const file = await downloadOf(page, () => visualMenu(page, `visual-export-${ext}`), `the ${ext} export`);
    expect(file.name, `the ${ext} export should be named kmila-canvas-<project>-<stamp>.${ext}`).toMatch(new RegExp(name.source + ext + '$'));
    expect(signature[ext](file.bytes), `the ${ext} export should be a ${ext.toUpperCase()} file (${file.bytes.length} bytes, starts ${JSON.stringify(file.bytes.subarray(0, 8).toString('latin1'))})`).toBe(true);
  }
});

test.describe('Simple', () => {
  test.use({ mode: 'simple' });

  test('an example\'s board runs in the editor with F5: a switch lights its LED, the rail pauses and resumes it', async ({ page }) => {
    await page.goto('/projects');
    await page.getByTestId('projects-examples').click();
    await page.locator('[data-testid="projects-examples-drawer"].is-open button.examples-gallery-card[data-example-id="full-adder"]').click();
    await expect(page, 'opening the example creates its project').toHaveURL(/\/editor\/.+/, { timeout: wait(15_000) });
    const editor = new EditorPage(page);
    await expect(editor.root).toBeVisible({ timeout: wait(15_000) });
    const ctx: EditorCtx = { editor, monaco: new Monaco(page), run: new RunBar(page), output: new OutputPanel(page), name: 'full-adder' };
    await pickFpga(page, ctx);

    await page.getByTestId('view-visual').click();
    await expect(widget(page, 'sw-a'), 'the example\'s board should show its switches').toBeVisible({ timeout: wait(20_000) });
    await page.keyboard.press('F5');
    await expect(page.getByTestId('visual-transport'), 'F5 in the Visual view runs the board').toBeVisible({ timeout: wait(30_000) });
    await expect(widget(page, 'led-sum'), 'with every switch off the sum is off').not.toHaveClass(/kviz-led--on/);
    await widget(page, 'sw-a').click();
    await expect(widget(page, 'led-sum'), 'A on: the sum lights (1 + 0 + 0)').toHaveClass(/kviz-led--on/, { timeout: wait(10_000) });
    await expect(widget(page, 'led-cout'), 'A on alone: no carry').not.toHaveClass(/kviz-led--on/);

    const play = page.getByTestId('visual-transport-play');
    await page.getByTestId('rail-run').click();
    await page.getByTestId('rail-run-pause').click();
    await expect(play, 'paused from the rail, the transport should offer Play').toHaveAttribute('aria-label', /^(Play|Reproducir)/, { timeout: wait(10_000) });
    const at = await shownTick(page);
    await page.waitForTimeout(wait(600));
    expect(await shownTick(page), 'paused from the rail, the board should not move').toBe(at);
    if (!(await page.getByTestId('rail-run-resume').isVisible())) await page.getByTestId('rail-run').click();
    await page.getByTestId('rail-run-resume').click();
    await expect.poll(() => shownTick(page), { message: 'resumed from the rail, the board goes on', timeout: wait(10_000) }).toBeGreaterThan(at);

    await page.getByTestId('editor-run').click();
    await expect(page.getByTestId('visual-transport'), 'the Simulate button stops the board').toBeHidden({ timeout: wait(10_000) });
  });
});

// UI2-E5: «Libre» said nothing of what it does (it is the fastest, 0 ms per tick) and no item led to the ms field.
test('«Personalizada…» opens the ms per tick field; a delay of no preset checks it; a value out of range says why', async ({ page }) => {
  await lampOnVisualPage(page, 'e5-speed');
  await page.getByTestId('visual-more-toggle').click();
  // The suite's instance speaks English: «Free» became «Max» (es «Máxima»).
  await expect(page.getByTestId('visual-speed-free'), 'the fastest speed is named «Max», not «Free»').toContainText('Max');
  await expect(page.getByTestId('visual-speed-custom'), 'with a preset speed, «Personalizada…» is not checked').toHaveAttribute('aria-checked', 'false');
  await page.getByTestId('visual-speed-custom').click();
  const ms = page.getByTestId('visual-speed-ms');
  await expect(ms, '«Personalizada…» should open the drawer with the ms per tick field focused').toBeFocused({ timeout: wait(5_000) });

  await ms.fill('50');
  await ms.press('Tab');
  await expect(page.getByTestId('visual-speed-ms-error'), 'a delay in range has no complaint').toHaveCount(0);
  await closeRunOptions(page);
  await page.getByTestId('visual-more-toggle').click();
  await expect(page.getByTestId('visual-speed-custom'), '50 ms is no preset: «Personalizada…» is checked').toHaveAttribute('aria-checked', 'true');
  await expect(page.getByTestId('visual-speed-custom'), 'and shows the delay').toContainText('50');
  await page.keyboard.press('Escape');

  await openRunOptions(page);
  await ms.fill('5000');
  await ms.press('Tab');
  const error = page.getByTestId('visual-speed-ms-error');
  await expect(error, 'a delay out of range should say what is allowed and that the speed stays').toBeVisible();
  await expect(error).toContainText('5000');
  await expect(error).toContainText('1000');
  await closeRunOptions(page);
});

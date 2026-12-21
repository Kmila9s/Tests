import { test, expect, wait } from '../../../fixtures/func';
import { newEditor } from '../../../helpers/funcEditor';
import { head, heads, zoneDivider, zoneSizes, openView, closeView, panelMenu, pointerDrag } from '../../../helpers/funcWorkbench';

/**
 * UI2-C6 · the editor's workbench in Advanced at 1440×900, what 13-ui2/workbench.spec.ts does not cover:
 * floating and docking a panel, its move and resize, the sections taken out by their grip and sent home,
 * dragging a tab to another stack or to the canvas, the panel menu (split, move, hide), every preset with its
 * zone sizes, «revert», saving for every project, the timeline fold and a broken saved arrangement.
 * Sizes are read from the dividers' aria-valuenow (% of the workbench), places from the stack headers.
 */
test.use({ mode: 'advanced' });

test('a panel floats, moves by its header, resizes from its corner and docks back', async ({ page }) => {
  await newEditor(page, 'c6-float');
  await panelMenu(page, 'waves', 'wb-float-waves');
  const waves = head(page, 'waves');
  await expect(waves, '«Flotar» should make the waves a floating panel').toHaveClass(/wb-head--float/);
  await expect(page.locator('.wb > .wb-panel--float[data-panel="waves"]'), 'its body should float with it').toHaveCount(1);

  const before = (await waves.boundingBox())!;
  await pointerDrag(page, waves.locator('.wb-head__fill'), { x: before.x + before.width / 2 - 120, y: before.y + before.height / 2 + 60 });
  await expect.poll(async () => {
    const b = (await waves.boundingBox())!;
    return Math.round(b.x - before.x) < -60 && Math.round(b.y - before.y) > 30 ? 'moved' : `at ${Math.round(b.x)},${Math.round(b.y)} (was ${Math.round(before.x)},${Math.round(before.y)})`;
  }, { message: 'dragging the header should move the floating panel left and down' }).toBe('moved');

  const frame = page.locator('.wb > .wb-float-frame[data-panel="waves"]');
  const sized = (await frame.boundingBox())!;
  const grip = frame.locator('.wb-float-grip');
  await pointerDrag(page, grip, { x: sized.x + sized.width + 80, y: sized.y + sized.height + 50 });
  await expect.poll(async () => {
    const b = (await frame.boundingBox())!;
    return b.width > sized.width + 40 && b.height > sized.height + 25 ? 'bigger' : `${Math.round(b.width)}×${Math.round(b.height)} (was ${Math.round(sized.width)}×${Math.round(sized.height)})`;
  }, { message: 'dragging the corner grip should make the floating panel bigger' }).toBe('bigger');

  await panelMenu(page, 'waves', 'wb-dock-waves');
  await expect(waves, '«Acoplar» should put the waves back in a zone').not.toHaveClass(/wb-head--float/);
  await expect(waves, 'the waves dock in their own zone, the bottom').toHaveAttribute('data-zone', 'bottom');
});

test('a section comes out by its grip (click or Enter), goes to the right by a drag and back home', async ({ page }) => {
  await newEditor(page, 'c6-grip');
  await expect(head(page, 'files'), 'the files start inside the design panel, not as a stack of their own').toHaveCount(0);
  await page.getByTestId('wb-grip-files').click();
  await expect(head(page, 'files'), 'pressing the grip should make the files a panel of their own').toHaveCount(1);
  await expect(page.getByTestId('wb-grip-files'), 'on its own panel the section has no grip').toHaveCount(0);
  await panelMenu(page, 'files', 'wb-home-files');
  await expect(head(page, 'files'), '«Volver a Diseño» should put the files back inside the design panel').toHaveCount(0);
  await expect(page.getByTestId('wb-grip-files'), 'back home the grip shows again').toBeVisible();

  await page.getByTestId('wb-grip-resources').focus();
  await page.keyboard.press('Enter');
  await expect(head(page, 'resources'), 'Enter on the grip should take the section out too').toHaveCount(1);
  await panelMenu(page, 'resources', 'wb-home-resources');
  await expect(head(page, 'resources')).toHaveCount(0);

  const canvas = page.locator('[data-wb-view="Code"]');
  await pointerDrag(page, page.getByTestId('wb-grip-resources'), { target: canvas, at: { x: 0.93, y: 0.4 } });
  await expect(head(page, 'resources'), 'dropped at the right edge of the canvas the section heads a stack of the right zone')
    .toHaveAttribute('data-zone', 'right');
  await panelMenu(page, 'resources', 'wb-home-resources');
  await expect(head(page, 'resources'), 'and goes home again from its menu').toHaveCount(0);
});

test('a tab dragged onto another stack joins it; dropped in the middle of the canvas it floats', async ({ page }) => {
  await newEditor(page, 'c6-tab');
  const output = page.getByTestId('timeline-tab-output');
  await expect(output, 'the output starts as a tab of the bottom stack').toBeVisible();

  await pointerDrag(page, output, { target: head(page, 'inspector') });
  await expect(head(page, 'inspector'), 'dropped on the inspector\'s header the output should join that stack')
    .toHaveAttribute('data-panels', /\boutput\b/);
  await expect(head(page, 'output'), 'the output stack is the inspector\'s, on the right').toHaveAttribute('data-zone', 'right');

  await pointerDrag(page, page.getByTestId('timeline-tab-output'), { target: page.locator('[data-wb-view="Code"]'), at: { x: 0.5, y: 0.45 } });
  await expect(head(page, 'output'), 'dropped in the middle of the canvas the output should float').toHaveClass(/wb-head--float/);
  await panelMenu(page, 'output', 'wb-dock-output');
  await expect(head(page, 'output'), 'docked, the output goes back to the bottom').toHaveAttribute('data-zone', 'bottom');
});

test('the panel menu splits a stack, moves a panel to another zone and hides it in this view', async ({ page }) => {
  await newEditor(page, 'c6-menu');
  const stacks = await heads(page).count();
  await page.getByTestId('timeline-tab-output').click();
  await panelMenu(page, 'output', 'wb-split-output-end');
  await expect.poll(() => heads(page).count(), { message: '«Dividir a un lado» should make the output a stack of its own' }).toBe(stacks + 1);
  await expect(head(page, 'output'), 'the new stack stays in the bottom zone').toHaveAttribute('data-zone', 'bottom');

  await panelMenu(page, 'output', 'wb-move-output-right');
  await expect(head(page, 'output'), '«Mover a la derecha» should put the output in the right zone').toHaveAttribute('data-zone', 'right');
  await panelMenu(page, 'output', 'wb-move-output-bottom');
  await expect(head(page, 'output'), '«Mover abajo» should bring it back to the bottom').toHaveAttribute('data-zone', 'bottom');

  await panelMenu(page, 'output', 'wb-hide-output');
  await expect(head(page, 'output'), '«Ocultar en esta vista» should take the output out of the workbench').toHaveCount(0);
  await openView(page);
  await expect(page.getByTestId('wb-draft'), 'what the menu changes is a draft until saved').toBeVisible();
  await page.getByTestId('wb-revert').click();
  await expect(page.getByTestId('wb-draft'), '«Descartar» should drop the draft').toBeHidden();
  await closeView(page);
  await expect(head(page, 'output'), 'after «Descartar» the output is back').toHaveCount(1);
});

test('each preset lays out its zones; «Descartar» goes back to what is saved', async ({ page }) => {
  await newEditor(page, 'c6-presets');
  const factory = { Left: 16, Right: 20, Bottom: 32 };
  expect(await zoneSizes(page), 'the factory arrangement: left 16 %, right 20 %, bottom 32 %').toEqual(factory);

  await openView(page);
  await page.getByTestId('wb-preset-write').click();
  await expect.poll(() => zoneSizes(page), { message: '«Escribir» hides the inspector in Code and leaves the bottom at 22 %' })
    .toEqual({ Left: 16, Bottom: 22 });
  await expect(head(page, 'inspector'), '«Escribir» hides the inspector in Code').toHaveCount(0);

  await page.getByTestId('wb-preset-debug').click();
  await expect.poll(() => zoneSizes(page), { message: '«Depurar» gives the bottom 45 % and the right 22 %' })
    .toEqual({ Left: 16, Right: 22, Bottom: 45 });

  await page.getByTestId('wb-preset-focus').click();
  await expect.poll(() => heads(page).count(), { message: '«Enfoque» leaves only the canvas' }).toBe(0);

  await page.getByTestId('wb-preset-visual').click();
  await expect.poll(() => zoneSizes(page), { message: '«Visual» leaves the bottom at 36 %' }).toMatchObject({ Bottom: 36 });

  await page.getByTestId('wb-revert').click();
  await expect.poll(() => zoneSizes(page), { message: '«Descartar» goes back to the saved (factory) arrangement' }).toEqual(factory);
  await closeView(page);

  await openView(page);
  await page.getByTestId('wb-preset-visual').click();
  await closeView(page);
  await page.getByTestId('view-visual').click();
  await expect(head(page, 'visual-inspector'), 'in Visual, «Visual» puts the widget inspector beside the waves, in the bottom zone')
    .toHaveAttribute('data-zone', 'bottom');
});

test('«Guardar acomodo» for every project survives a reload and another project uses it', async ({ page }) => {
  const first = await newEditor(page, 'c6-save-all');
  const firstUrl = page.url();
  await openView(page);
  await page.getByTestId('wb-preset-debug').click();
  await page.getByTestId('wb-save').click();
  await expect(page.getByTestId('wb-save-all'), 'a project on the global arrangement proposes saving it for every project').toHaveAttribute('aria-checked', 'true');
  await page.getByTestId('wb-save-confirm').click();
  await expect(page.getByTestId('wb-save-dialog'), 'a successful save closes the dialog').toBeHidden();
  await expect(page.getByTestId('wb-draft'), 'saved, there is no draft').toBeHidden();
  await closeView(page);

  await page.reload();
  await expect(zoneDivider(page, 'Bottom'), `after a reload «${first.name}» keeps the saved arrangement (bottom 45 %)`).toHaveAttribute('aria-valuenow', '45', { timeout: wait(20_000) });
  await newEditor(page, 'c6-save-all-other');
  await expect(zoneDivider(page, 'Bottom'), 'another project uses the arrangement saved for every project').toHaveAttribute('aria-valuenow', '45', { timeout: wait(20_000) });

  // Back to the factory arrangement for the tests after this one (the arrangement is kept on this device).
  await openView(page);
  await page.getByTestId('wb-preset-factory').click();
  await page.getByTestId('wb-save').click();
  await page.getByTestId('wb-save-confirm').click();
  await expect(page.getByTestId('wb-save-dialog')).toBeHidden();
  await page.goto(firstUrl);
  await expect(zoneDivider(page, 'Bottom'), 'the factory arrangement saved again').toHaveAttribute('aria-valuenow', '32', { timeout: wait(20_000) });
});

test('the timeline folds, stays folded after a reload and a tab unfolds it', async ({ page }) => {
  await newEditor(page, 'c6-fold');
  const fold = page.getByTestId('timeline-fold');
  await expect(fold, 'the bottom zone starts unfolded').toHaveAttribute('aria-expanded', 'true');
  await fold.click();
  await expect(fold, 'the fold button should fold the bottom zone').toHaveAttribute('aria-expanded', 'false');
  await expect(head(page, 'waves'), 'a folded zone shows only its headers').toHaveClass(/is-folded/);

  await page.reload();
  await expect(page.getByTestId('timeline-fold'), 'folded is remembered on this device (kmila-tl-folded)').toHaveAttribute('aria-expanded', 'false', { timeout: wait(20_000) });
  await page.getByTestId('timeline-tab-output').click();
  await expect(page.getByTestId('timeline-fold'), 'picking a tab of the folded zone unfolds it').toHaveAttribute('aria-expanded', 'true');
});

test('a broken saved arrangement is reported with its reason and the factory one is used', async ({ page }) => {
  await page.addInitScript(() => {
    if (!sessionStorage.getItem('c6-broken')) {
      localStorage.setItem('kmila-workbench', '{"version":1,"zones":');
      sessionStorage.setItem('c6-broken', '1');
    }
  });
  await newEditor(page, 'c6-broken');
  const toast = page.locator('.kmila-toast', { hasText: /not a valid layout|no es un acomodo válido/ });
  await expect(toast, 'the App should say the saved arrangement is not valid and that the factory one is on show').toBeVisible({ timeout: wait(20_000) });
  await expect(toast, 'the message should say where the JSON broke (line, position and why)').toContainText(/(line|línea) \d+, (position|posición) \d+: \S/);
  expect(await zoneSizes(page), 'the factory arrangement is on show').toEqual({ Left: 16, Right: 20, Bottom: 32 });
  await page.evaluate(() => localStorage.removeItem('kmila-workbench'));
});

// UI2-E3: the columns started at their floor (UI1's widths), so a drag that narrowed one snapped back on release;
// no test dragged a zone divider with the mouse (13-ui2 used the keyboard and read aria-valuenow, not the screen).
test('dragging a zone divider with the mouse narrows the files and lowers the timeline on screen', async ({ page }) => {
  await newEditor(page, 'e3-drag');
  const left = zoneDivider(page, 'Left');
  const before = (await left.boundingBox())!;
  await pointerDrag(page, left, { x: before.x - 70, y: before.y + before.height / 2 });
  await expect.poll(async () => {
    const b = (await left.boundingBox())!;
    return b.x < before.x - 35 ? 'narrower' : `the divider is at x=${Math.round(b.x)} (was ${Math.round(before.x)})`;
  }, { message: 'dragging the Files divider 70 px to the left should narrow the files column on screen' }).toBe('narrower');

  const bottom = zoneDivider(page, 'Bottom');
  const low = (await bottom.boundingBox())!;
  await pointerDrag(page, bottom, { x: low.x + low.width / 2, y: low.y + 60 });
  await expect.poll(async () => {
    const b = (await bottom.boundingBox())!;
    return b.y > low.y + 30 ? 'lower' : `the divider is at y=${Math.round(b.y)} (was ${Math.round(low.y)})`;
  }, { message: 'dragging the timeline divider 60 px down should make the timeline smaller on screen' }).toBe('lower');

  for (const zone of ['Left', 'Right', 'Bottom'] as const) {
    const d = zoneDivider(page, zone);
    const [min, max] = [Number(await d.getAttribute('aria-valuemin')), Number(await d.getAttribute('aria-valuemax'))];
    expect(min > 0 && max < 100 && min < max, `the ${zone} divider should say its real limits, not 0–100 (got ${min}–${max})`).toBe(true);
  }
});

test.describe('Simple', () => {
  test.use({ mode: 'simple' });

  test('Simple keeps its layout and says that arranging is in Advanced, with a button that switches', async ({ page }) => {
    await newEditor(page, 'e3-hint');
    const hint = page.getByTestId('hint-editor-arrange-advanced');
    await expect(hint, 'the files column should say that arranging the editor is in Advanced').toBeVisible({ timeout: wait(10_000) });
    await expect(page.locator('.wb-div'), 'Simple has no dividers').toHaveCount(0);
    await page.getByTestId('editor-arrange-advanced').click();
    await expect.poll(() => page.evaluate(() => localStorage.getItem('kmila-ui-mode')), { message: 'the hint\'s button should switch to Advanced' }).toBe('advanced');
    // A divider is 0 px wide (its grab strip is a ::before), so it is looked for, not «visible».
    await expect(zoneDivider(page, 'Left'), 'in Advanced, at 1440 px, the zones have their dividers').toHaveCount(1, { timeout: wait(10_000) });
  });
});

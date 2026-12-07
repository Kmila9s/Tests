import { test, expect, Page } from '@playwright/test';

/**
 * UI2-A — the editor's workbench in Advanced: what shows per view, resizing, moving, maximizing,
 * two views of the canvas, and «Guardar acomodo» for every project or only this one (the
 * project's .kmila-layout.json). Simple and narrow windows keep the UI1 editor. Every test runs
 * in a fresh browser context (nothing saved on the device) with a project of its own, and fails
 * on any console error. The .kmila round trip and broken files are covered by the unit tests
 * (ProjectLayoutStoreTests, WorkbenchLayoutJsonTests).
 */

/** A new empty project, opened in the editor; its id. */
async function newProject(page: Page, name: string): Promise<string> {
  await page.goto('/projects/create');
  await page.getByTestId('new-project-template-empty').click();
  await page.getByTestId('new-project-name').fill(name);
  await page.getByTestId('new-project-create').click();
  await page.waitForURL(/\/editor\/\d+/, { timeout: 20_000 });
  await expect(page.getByTestId('workbench'), 'the editor did not render its workbench').toBeVisible({ timeout: 20_000 });
  return page.url().match(/\/editor\/(\d+)/)![1];
}

async function openEditor(page: Page, id: string) {
  await page.goto(`/editor/${id}`);
  await expect(page.getByTestId('workbench'), `the editor of project ${id} did not render its workbench`).toBeVisible({ timeout: 20_000 });
  await page.waitForTimeout(800);
}

async function openView(page: Page) {
  await page.getByTestId('editor-more').click();
  await page.getByTestId('editor-more-view').click();
  await expect(page.getByTestId('wb-view'), '⋯ › Vista did not open').toBeVisible();
}

async function closeView(page: Page) {
  await page.keyboard.press('Escape');
  await expect(page.getByTestId('wb-view')).toBeHidden();
}

/** The stack header holding <panel> (one per stack in the wide workbench). */
const head = (page: Page, panel: string) => page.locator(`.wb > .wb-head[data-panels~="${panel}"]`);

/** The views of the canvas on show, left to right then top to bottom. */
async function views(page: Page) {
  return page.evaluate(() => [...document.querySelectorAll<HTMLElement>('[data-wb-view]')].filter(v => !v.hidden).map(v => {
    const r = v.getBoundingClientRect();
    return { view: v.dataset.wbView!, x: Math.round(r.x), y: Math.round(r.y), w: Math.round(r.width), h: Math.round(r.height) };
  }));
}

function watchErrors(page: Page): string[] {
  const errors: string[] = [];
  page.on('pageerror', (e) => errors.push(e.message));
  page.on('console', (m) => { if (m.type() === 'error') errors.push(m.text()); });
  return errors;
}

test.describe('UI2 workbench, Advanced 1440×900', () => {
  test.use({ viewport: { width: 1440, height: 900 } });
  test.beforeEach(async ({ page }) => {
    await page.addInitScript(() => localStorage.setItem('kmila-ui-mode', 'advanced'));
  });

  test('hiding is per view and the draft goes back to what is saved on reopening', async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    const id = await newProject(page, `UI2-Hide-${Date.now()}`);
    await expect(head(page, 'output'), 'the output should be a panel of the factory arrangement').toHaveCount(1);

    await openView(page);
    await page.getByTestId('wb-show-output').click();
    await expect(page.getByTestId('wb-draft'), 'hiding a panel should be a draft until saved').toBeVisible();
    await closeView(page);
    await expect(head(page, 'output'), 'the output hidden in Code should leave the workbench').toHaveCount(0);

    await page.getByTestId('view-blocks').click();
    await page.waitForTimeout(800);
    await expect(head(page, 'output'), 'hiding is per view: the output hidden in Code should still be in Blocks').toHaveCount(1);

    await openEditor(page, id);
    await expect(head(page, 'output'), 'reopening the project should drop the draft and show the saved arrangement').toHaveCount(1);
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });

  test('a divider resizes with the keyboard, a panel moves by its menu and maximizes', async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await newProject(page, `UI2-Move-${Date.now()}`);

    const left = page.locator('.wb-div[data-kind="zone"][data-zone="Left"]');
    const before = Number(await left.getAttribute('aria-valuenow'));
    await left.focus();
    for (let i = 0; i < 3; i++) await page.keyboard.press('ArrowRight');
    await expect.poll(async () => Number(await left.getAttribute('aria-valuenow')),
      `three right arrows on the left divider should widen the column (it was ${before} %)`).toBeGreaterThan(before);

    await page.getByTestId('wb-menu-waves').click();
    await page.getByTestId('wb-move-waves-left').click();
    await expect(head(page, 'waves'), 'the waves moved to the left column should head a stack there').toBeVisible();
    // The header is drawn again as the stacks settle: wait for its place rather than read it once.
    await expect.poll(async () => {
      const b = await head(page, 'waves').boundingBox();
      return b ? (b.x < 400 ? 'left' : `at x=${Math.round(b.x)}`) : 'not drawn';
    }, "the waves' stack should settle in the left column (its header's x under 400)").toBe('left');

    await page.getByTestId('wb-max-waves').click();
    await expect(page.locator('.wb > .wb-head'), 'a maximized panel should be the only stack').toHaveCount(1);
    await page.getByTestId('wb-max-waves').click();
    await expect.poll(() => page.locator('.wb > .wb-head').count(), 'restoring should bring the other stacks back').toBeGreaterThan(1);
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });

  test('two views of the canvas side by side, then one again', async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await newProject(page, `UI2-Beside-${Date.now()}`);

    await page.getByTestId('editor-beside').click();
    await page.getByTestId('editor-beside-blocks').click();
    await expect.poll(async () => (await views(page)).length, 'Blocks beside should put two views on show').toBe(2);
    const [a, b] = await views(page);
    expect(a.view === 'Code' && b.view === 'Blocks' && a.x + a.w <= b.x && a.y === b.y,
      `the code and the blocks should sit side by side; got ${JSON.stringify([a, b])}`).toBeTruthy();
    await expect(page.locator('.wb-div[data-kind="canvas"]'), 'a divider should share the canvas between the two').toHaveCount(1);

    await page.getByTestId('editor-beside').click();
    await page.getByTestId('editor-beside-close').click();
    await expect.poll(async () => (await views(page)).map(v => v.view).join(' '), 'closing the view beside should leave the code alone').toBe('Code');
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });

  test('«Guardar acomodo» only for this project writes its file, survives a reload and can go back to the global one', async ({ page }) => {
    test.setTimeout(180_000);
    const errors = watchErrors(page);
    const other = await newProject(page, `UI2-Global-${Date.now()}`);
    const id = await newProject(page, `UI2-Own-${Date.now()}`);
    const tree = page.locator('.files-list', { hasText: '.kmila-layout.json' });

    await openView(page);
    await expect(page.getByTestId('wb-origin-text'), 'a new project should use the global arrangement').toContainText(/global/i);
    await page.getByTestId('wb-show-output').click();
    await page.getByTestId('wb-save').click();
    const dialog = page.getByTestId('wb-save-dialog');
    await expect(dialog, '«Guardar acomodo…» should open the dialog').toBeVisible();
    await expect(page.getByTestId('wb-save-all'), 'the dialog should propose where the arrangement in use comes from').toHaveAttribute('aria-checked', 'true');
    await page.getByTestId('wb-save-project').click();
    await expect(page.getByTestId('wb-save-explain'), 'only this project: the dialog should name the file it writes').toContainText('.kmila-layout.json');
    await page.getByTestId('wb-save-confirm').click();
    await expect(dialog, 'a successful save should close the dialog').toBeHidden();
    await expect(page.getByTestId('wb-origin-text'), 'the project should now use its own arrangement').toContainText('.kmila-layout.json');
    await closeView(page);
    await expect(tree, 'the project file should show in the file tree').toHaveCount(1);

    await openEditor(page, id);
    await expect(head(page, 'output'), 'after a reload the project should open with its own arrangement (output hidden)').toHaveCount(0);
    await openEditor(page, other);
    await expect(head(page, 'output'), 'another project should keep the global arrangement (output on show)').toHaveCount(1);

    await openEditor(page, id);
    await page.keyboard.press('ControlOrMeta+Shift+KeyS');
    await expect(dialog, 'Ctrl/⌘+Shift+S should open «Guardar acomodo»').toBeVisible();
    await page.keyboard.press('Escape');
    await expect(dialog, 'Esc should close the dialog').toBeHidden();

    await openView(page);
    await page.getByTestId('wb-use-global').click();
    await expect(page.getByTestId('wb-origin-text'), '«Usar el acomodo global» should put the project back on the global arrangement').toContainText(/global/i);
    await closeView(page);
    await expect(head(page, 'output'), 'the global arrangement should be on show').toHaveCount(1);
    await expect(tree, 'the project file should be gone from the tree').toHaveCount(0);
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });

  test('a named arrangement is listed, applied and removed', async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await newProject(page, `UI2-Named-${Date.now()}`);
    await openView(page);
    await page.getByTestId('wb-preset-focus').click();
    await page.getByTestId('wb-named-name').fill('Mi enfoque');
    await page.getByTestId('wb-named-save').click();
    const use = page.getByTestId('wb-named-use').filter({ hasText: 'Mi enfoque' });
    await expect(use, 'the named arrangement should be listed').toHaveCount(1);
    await page.getByTestId('wb-preset-factory').click();
    await use.click();
    await expect(page.getByTestId('wb-draft'), 'applying a named arrangement should be a draft until saved').toBeVisible();
    await page.locator('.wb-view__named-row', { hasText: 'Mi enfoque' }).getByTestId('wb-named-remove').click();
    await expect(use, 'removed, it should leave the list').toHaveCount(0);
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });
});

test.describe('UI2 workbench, Advanced 1024×768 with touch', () => {
  test.use({ viewport: { width: 1024, height: 768 }, hasTouch: true });
  test.beforeEach(async ({ page }) => {
    await page.addInitScript(() => localStorage.setItem('kmila-ui-mode', 'advanced'));
  });

  test('the workbench lays out zones and the save dialog is a card', async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await newProject(page, `UI2-Touch-${Date.now()}`);
    await expect(page.locator('.wb > .wb-head').first(), 'from 64em the workbench should lay out zones').toBeVisible();
    await openView(page);
    await page.getByTestId('wb-save').tap();
    const box = await page.getByTestId('wb-save-dialog').boundingBox();
    expect(box && Math.abs(box.x + box.width / 2 - 512) < 4,
      `the save dialog should be centered; its box is ${JSON.stringify(box)}`).toBeTruthy();
    const confirm = await page.getByTestId('wb-save-confirm').boundingBox();
    expect(confirm && confirm.height >= 43.5, `the save button should be at least 44 px tall to tap; it is ${confirm?.height}`).toBeTruthy();
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });
});

test.describe('UI2 workbench, what stays as in UI1', () => {
  test('Simple offers no arrangement and a narrow Advanced window keeps the drawers', async ({ page }) => {
    test.setTimeout(120_000);
    const errors = watchErrors(page);
    await page.setViewportSize({ width: 1440, height: 900 });
    await page.addInitScript(() => { if (!sessionStorage.getItem('ui2-mode')) { sessionStorage.setItem('ui2-mode', '1'); localStorage.setItem('kmila-ui-mode', 'simple'); } });
    const id = await newProject(page, `UI2-Simple-${Date.now()}`);
    await page.getByTestId('editor-more').click();
    await expect(page.getByTestId('editor-more-view'), 'Simple should not offer ⋯ › Vista').toHaveCount(0);
    await page.keyboard.press('Escape');

    await page.evaluate(() => localStorage.setItem('kmila-ui-mode', 'advanced'));
    await page.setViewportSize({ width: 1000, height: 800 });
    await openEditor(page, id);
    await expect(page.locator('.wb > .wb-head'), 'below 64em Advanced should keep the UI1 drawers, with no zones').toHaveCount(0);
    expect(errors, `console errors:\n  ${errors.join('\n  ')}`).toEqual([]);
  });
});

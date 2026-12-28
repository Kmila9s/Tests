import { Locator, Page } from '@playwright/test';
import { test, expect, downloadOf, unique, wait } from '../../../fixtures/func';
import { ConfirmDialog } from '../../../pageobjects/ConfirmDialog';
import { ProjectsPage } from '../../../pageobjects/ProjectsPage';

/**
 * UI2-C9 · Ajustes, Registros, Fuentes y Privacidad. Settings are the server's (SQLite, shared by every browser),
 * so each test that changes one puts it back. User FPGAs, languages and libraries go to the instance's own
 * KmilaData (run-func.sh sets KMILA_DATA_DIR), never the user's.
 */
test.describe.configure({ mode: 'serial' });

async function openSettings(page: Page) {
  await page.goto('/settings');
  await expect(page.getByTestId('settings-page'), '/settings should open').toBeVisible({ timeout: wait(20_000) });
}

const toast = (page: Page, text: RegExp) => page.locator('.kmila-toast').filter({ hasText: text }).first();

test('appearance: theme, text size, wave style and reading mode apply at once and stay after a reload', async ({ page }) => {
  await openSettings(page);
  const html = page.locator('html');
  const theme0 = await page.getByTestId('theme-switcher').locator('[aria-checked="true"]').getAttribute('data-testid');

  await page.getByTestId('theme-light').click();
  await expect(html, 'light theme').toHaveAttribute('data-bs-theme', 'light');
  await page.getByTestId('text-size-lg').click();
  await expect.poll(() => page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue('--user-text-scale').trim()),
    { message: 'a larger text size raises --user-text-scale' }).not.toBe('1');
  await page.getByTestId('wave-style-classic').click();
  const reading = page.getByTestId('settings-reading-mode');
  const reading0 = await html.getAttribute('data-reading');
  await reading.click();
  const readingOn = reading0 === 'on' ? 'off' : 'on';
  await expect(html, 'the reading switch here is the lessons\' one').toHaveAttribute('data-reading', readingOn);

  await page.reload();
  await expect(page.getByTestId('settings-page')).toBeVisible({ timeout: wait(20_000) });
  await expect(html, 'the theme stays after a reload').toHaveAttribute('data-bs-theme', 'light');
  await expect(page.getByTestId('text-size-lg'), 'the text size stays').toHaveAttribute('aria-checked', 'true');
  await expect(page.getByTestId('wave-style-classic'), 'the wave style stays').toHaveAttribute('aria-checked', 'true');
  await expect(html, 'reading mode stays').toHaveAttribute('data-reading', readingOn);

  await page.getByTestId(theme0 ?? 'theme-dark').click();
  await page.getByTestId('text-size-md').click();
  await page.getByTestId('wave-style-kmila').click();
  await page.getByTestId('settings-reading-mode').click();
  await expect(html, 'reading mode put back').toHaveAttribute('data-reading', reading0 ?? 'off');
});

test('editor and simulation preferences are kept: sync mode, live replay, initial values, buffer, library build', async ({ page }) => {
  await openSettings(page);
  const sync = page.getByTestId('settings-editor-sync');
  const live = page.getByTestId('settings-live-replay');
  const init = page.getByTestId('settings-initial-values');
  const ring = page.getByTestId('settings-ring-buffer');
  const lib = page.getByTestId('settings-lib-build');
  const before = {
    sync: await sync.inputValue(), live: await live.isChecked(), init: await init.isChecked(),
    ring: await ring.inputValue(), lib: await lib.inputValue(),
  };
  const libOther = await lib.locator('option').evaluateAll((os, cur) => (os as HTMLOptionElement[]).map((o) => o.value).find((v) => v !== cur) ?? cur, before.lib);
  const ringOther = String(Number(before.ring) + 1000);

  await sync.selectOption(before.sync === 'auto' ? 'manual' : 'auto');
  await live.setChecked(!before.live);
  await init.setChecked(!before.init);
  await ring.fill(ringOther);
  await ring.blur();
  await lib.selectOption(libOther);

  await page.reload();
  await expect(page.getByTestId('settings-page')).toBeVisible({ timeout: wait(20_000) });
  expect(await sync.inputValue(), 'the sync mode is kept').toBe(before.sync === 'auto' ? 'manual' : 'auto');
  expect(await live.isChecked(), 'live replay is kept').toBe(!before.live);
  expect(await init.isChecked(), 'the initial values choice is kept').toBe(!before.init);
  expect(await ring.inputValue(), 'the Visual buffer size is kept').toBe(ringOther);
  expect(await lib.inputValue(), 'the library build mode is kept').toBe(libOther);

  await sync.selectOption(before.sync);
  await live.setChecked(before.live);
  await init.setChecked(before.init);
  await ring.fill(before.ring);
  await ring.blur();
  await lib.selectOption(before.lib);
  await page.reload();
  await expect(page.getByTestId('settings-page')).toBeVisible({ timeout: wait(20_000) });
  expect(await ring.inputValue(), 'put back').toBe(before.ring);

  await page.getByTestId('settings-lib-cache-clear').click();
  await expect(toast(page, /\d/), 'clearing the library cache says how many files it removed').toBeVisible();
});

/** Deletes an imported asset: its button asks first (user decision 2026-12-13), and confirming deletes it. */
async function deleteConfirmed(page: Page, button: Locator) {
  await button.click();
  const ask = new ConfirmDialog(page);
  await expect(ask.root, 'deleting an imported file asks first').toBeVisible();
  await ask.confirmDanger.click();
  await expect(ask.root, 'confirming closes the question').toHaveCount(0);
}

test('a user FPGA: the template downloads, imports, shows in the picker and deletes; a broken one says why', async ({ page }) => {
  await openSettings(page);
  const template = await downloadOf(page, () => page.getByTestId('settings-fpga-template').click(), 'the FPGA template');
  expect(template.name, 'the template is fpga-template.json').toBe('fpga-template.json');
  const model = 'KMILA-TEST-FPGA';
  const json = JSON.parse(template.text);
  json.model = model;
  json.family = 'Kmila test';

  await page.getByTestId('settings-fpga-import').setInputFiles({ name: 'kmila-test-fpga.json', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(json)) });
  const item = page.getByTestId('settings-asset-name').filter({ hasText: 'kmila-test-fpga.json' });
  await expect(item, 'the imported FPGA is listed').toBeVisible();

  await page.getByTestId('settings-sim-fpga-change').click();
  await expect(page.getByText(model).first(), 'and the FPGA picker offers it').toBeVisible();
  await page.keyboard.press('Escape');

  await page.getByTestId('settings-fpga-import').setInputFiles({ name: 'broken.json', mimeType: 'application/json', buffer: Buffer.from('{ "model": ') });
  const failed = toast(page, /broken\.json/);
  await expect(failed, 'a broken file names itself').toBeVisible();
  await expect(failed, 'and says where it breaks').toContainText(/line|línea|\d/i);

  const fpgaDelete = page.locator('.settings-list__item', { has: item }).getByTestId('settings-fpga-delete');
  await fpgaDelete.click();
  const ask = new ConfirmDialog(page);
  await expect(ask.root, 'deleting an imported FPGA asks first (user decision 2026-12-13)').toBeVisible();
  await expect(ask.body, 'and names the file it deletes').toContainText((await item.innerText()).trim());
  await ask.cancelSecondary.click();
  await expect(ask.root, 'Cancel closes the question').toHaveCount(0);
  await expect(item, 'and keeps the FPGA').toBeVisible();
  await deleteConfirmed(page, fpgaDelete);
  await expect(item, 'deleting removes it from the list').toHaveCount(0);
});

test('a user language and a user library: import, list, view and delete', async ({ page }) => {
  await openSettings(page);
  const template = await downloadOf(page, () => page.getByTestId('settings-lang-template').click(), 'the language template');
  expect(template.name).toBe('language-template.json');
  const lang = JSON.parse(template.text);
  lang.__LANG_NAME__ = 'Kmila de prueba';
  await page.getByTestId('settings-lang-import').setInputFiles({ name: 'zz.json', mimeType: 'application/json', buffer: Buffer.from(JSON.stringify(lang)) });
  const langItem = page.getByTestId('settings-asset-name').filter({ hasText: 'Kmila de prueba' });
  await expect(langItem, 'the language is listed by its own name').toBeVisible();
  const dict = await downloadOf(page, () => page.getByTestId('settings-lang-export').click(), 'the current dictionary');
  expect(Object.keys(JSON.parse(dict.text)).length, 'the current dictionary has every key').toBeGreaterThan(500);
  await deleteConfirmed(page, page.locator('.settings-list__item', { has: langItem }).getByTestId('settings-lang-delete'));
  await expect(langItem, 'deleting removes the language').toHaveCount(0);

  const pkg = 'library ieee;\nuse ieee.std_logic_1164.all;\n\npackage kmila_test_pkg is\n  constant WIDTH : integer := 4;\nend package;\n';
  await page.getByTestId('settings-lib-import').setInputFiles({ name: 'kmila_test_pkg.vhd', mimeType: 'text/plain', buffer: Buffer.from(pkg) });
  const libItem = page.locator('.settings-list__item', { has: page.getByTestId('settings-asset-name').filter({ hasText: 'kmila_test_pkg.vhd' }) });
  await expect(libItem, 'the library is listed').toBeVisible();
  await expect(libItem, 'with the packages it declares').toContainText('kmila_test_pkg');
  await libItem.getByTestId('settings-lib-view').click();
  await expect(page.locator('.modal.show'), 'viewing shows its source').toContainText('constant WIDTH');
  // Bootstrap ignores Esc while the dialog fades in; it takes the focus once it is shown.
  await expect.poll(() => page.evaluate(() => !!document.activeElement?.closest('.modal.show')),
    { message: 'the viewer should take the focus once shown' }).toBe(true);
  await page.keyboard.press('Escape');
  await expect(page.locator('.modal.show'), 'Esc closes the viewer').toHaveCount(0);
  await deleteConfirmed(page, libItem.getByTestId('settings-lib-delete'));
  await expect(libItem, 'deleting removes the library').toHaveCount(0);
});

test('learning progress resets after confirming; a project exports as a bundle; About links out', async ({ page }) => {
  const name = unique('c9-bundle');
  const projects = new ProjectsPage(page);
  await projects.goto();
  await projects.createProject(name, '');

  // Earlier tests may leave progress (the block exercise of c07 stays done): count from what is there.
  await openSettings(page);
  const count = page.getByTestId('settings-learn-count');
  const doneNow = async () => {
    const text = await count.innerText();
    const m = text.match(/\d+/);
    expect(m, `the progress count should hold a number, it reads «${text}»`).not.toBeNull();
    return Number(m![0]);
  };
  await expect(count, 'Settings shows the learning progress').toContainText(/\d/);
  const before = await doneNow();

  await page.goto('/learn/digital-fundamentals/01-number-systems');
  await page.getByTestId('lesson-complete').click();
  await expect(page.getByTestId('lesson-complete')).toHaveAttribute('aria-pressed', 'true');

  await openSettings(page);
  await expect.poll(doneNow, { message: `the lesson marked done is counted (before: ${before})` }).toBe(before + 1);
  await page.getByTestId('settings-learn-reset').click();
  const confirm = new ConfirmDialog(page);
  await expect(confirm.root, 'resetting the progress asks first').toBeVisible();
  await confirm.confirmDanger.click();
  await expect(count, 'and then no lesson is done').toContainText('0');

  await page.getByTestId('settings-bundle-project').selectOption({ label: name });
  const bundle = await downloadOf(page, () => page.getByTestId('settings-bundle-export').click(), 'the project bundle');
  expect(bundle.name, `a bundle is a .kmila file: «${bundle.name}»`).toMatch(/\.kmila$/);
  expect(bundle.text, 'it holds the project by its name').toContain(name);

  await expect(page.getByTestId('settings-about-version'), 'About shows the version').toHaveText(/\d+\.\d+/);
  await expect(page.getByTestId('settings-about-github'), 'GitHub opens outside').toHaveAttribute('target', '_blank');
  await page.getByTestId('settings-about-sources').click();
  await expect(page, 'About › Sources').toHaveURL(/\/sources$/);
});

test('Logs filter by level and text, pause, follow, export and clear; Sources filter; Privacy opens', async ({ page }) => {
  await page.goto('/logs');
  await expect(page.getByTestId('logs-page')).toBeVisible({ timeout: wait(20_000) });
  const count = page.getByTestId('logs-count');
  const read = async () => (await count.innerText()).split('/').map((s) => Number(s.trim()));
  await expect.poll(async () => (await read())[1], { message: 'the instance has written log entries' }).toBeGreaterThan(0);

  await page.getByTestId('logs-level-error').click();
  const [errors, total] = await read();
  expect(errors, 'error+ shows fewer entries than all').toBeLessThanOrEqual(total);
  await page.getByTestId('logs-level-all').click();
  await page.getByTestId('logs-search').fill('zzzz-no-such-entry');
  await expect.poll(async () => (await read())[0], { message: 'a search with no match shows none' }).toBe(0);
  await page.getByTestId('logs-search').fill('');

  const pause = page.getByTestId('logs-pause');
  await pause.click();
  await expect(pause, 'pause shows it is pressed').toHaveAttribute('aria-pressed', 'true');
  await pause.click();
  const follow = page.getByTestId('logs-autoscroll');
  const follow0 = await follow.getAttribute('aria-pressed');
  await follow.click();
  await expect(follow, 'autoscroll toggles').not.toHaveAttribute('aria-pressed', follow0 ?? '');
  await follow.click();

  const log = await downloadOf(page, () => page.getByTestId('logs-export').click(), 'the log export');
  expect(log.name, `the export is a .log or .txt: «${log.name}»`).toMatch(/\.(log|txt)$/);
  expect(log.text.length, 'with the entries').toBeGreaterThan(0);
  await page.getByTestId('logs-clear').click();
  await expect.poll(async () => (await read())[1], { message: 'clear empties the list' }).toBe(0);

  await page.goto('/sources');
  await expect(page.getByTestId('sources-page')).toBeVisible({ timeout: wait(20_000) });
  const items = page.locator('.sources-list__item');
  const all = await items.count();
  expect(all, 'the sources list its references').toBeGreaterThan(0);
  await page.getByTestId('sources-filter-preferred').click();
  await expect.poll(() => items.count(), { message: '«Recommended» leaves only those' }).toBeLessThan(all);
  await page.getByTestId('sources-filter-all').click();
  await expect.poll(() => items.count()).toBe(all);

  await page.goto('/privacy');
  await expect(page.getByTestId('privacy-page'), '/privacy opens').toBeVisible({ timeout: wait(20_000) });
});

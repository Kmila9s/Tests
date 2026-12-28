import { Page } from '@playwright/test';
import * as fs from 'fs';
import * as path from 'path';
import { test, expect, unique, downloadOf, wait } from '../../../fixtures/func';
import { ProjectsPage } from '../../../pageobjects/ProjectsPage';

/**
 * UI2-C2 · Proyectos (Pages/ProjectsView.razor): the new-project gallery, the examples gallery,
 * search, the order (last opened first) and each row's ⋯ menu — open, details, export, import
 * (as a project, as a sample, a broken file) and remove.
 */

/** The row's id (`project-row-<id>`) of the project called `name`. */
async function rowId(projects: ProjectsPage, name: string): Promise<string> {
  const id = (await projects.cardByName(name).getAttribute('data-testid'))?.replace('project-row-', '');
  if (!id) throw new Error(`no row for the project «${name}» in /projects`);
  return id;
}

/** The rows of /projects, once the list has loaded (counting earlier reads 0). */
async function rowCount(page: Page): Promise<number> {
  await expect(page.getByTestId('projects-list'), 'the projects list should load').toBeVisible({ timeout: wait(15_000) });
  return page.locator('[data-testid^="project-row-"]').count();
}

/** Sets a project's description with ⋯ › Details (the «New project» drawer asks only for the name). */
async function describe(page: Page, projects: ProjectsPage, name: string, description: string) {
  await projects.goto();
  await rowMenu(page, await rowId(projects, name), 'details');
  const drawer = page.locator('[data-testid="projects-details-drawer"].is-open');
  await drawer.getByTestId('project-details-description').fill(description);
  await drawer.getByTestId('project-details-save').click();
  await expect(projects.cardByName(name), `the row of «${name}» should show its new description`).toContainText(description);
  await page.keyboard.press('Escape');
}

async function rowMenu(page: Page, id: string, entry: 'open' | 'details' | 'export' | 'remove') {
  await page.getByTestId(`project-menu-${id}`).click();
  await page.getByTestId(`project-${entry}-${id}`).click();
}

test('the new-project gallery lists the templates; the library one offers to register the library', async ({ page }) => {
  const projects = new ProjectsPage(page);
  await page.goto('/projects/create');
  await expect(page.locator('[data-testid="projects-new-drawer"].is-open'), '/projects/create should open the new-project drawer').toBeVisible();
  for (const id of ['empty', 'counter', 'fsm', 'academic', 'library'])
    await expect(projects.templateCard(id), `the template «${id}» should be offered`).toBeVisible();

  await projects.templateCard('counter').click();
  await expect(projects.modalAutoImport, 'only the library template offers «register as a library»').toHaveCount(0);
  await projects.templateCard('library').click();
  await expect(projects.modalAutoImport, 'the library template offers «register as a library»').toBeVisible();

  const name = unique('c2-counter');
  await projects.templateCard('counter').click();
  await projects.modalNameInput.fill(name);
  await projects.modalSubmit.click();
  await expect(page, 'creating should open the new project in the editor').toHaveURL(/\/editor\/.+/, { timeout: wait(15_000) });
  await expect(page.getByTestId('editor-topbar')).toContainText(name);
  await expect(page.locator('.files-list'), 'the counter template should bring its VHDL files').toContainText(/\.vhdl?/);
});

test('the examples gallery searches and opens an example as a new project', async ({ page }) => {
  await page.goto('/projects');
  await page.getByTestId('projects-examples').click();
  const drawer = page.locator('[data-testid="projects-examples-drawer"].is-open');
  await expect(drawer).toBeVisible();
  const cards = drawer.locator('button.examples-gallery-card[data-example-id]');
  const total = await cards.count();
  expect(total, 'the gallery should list several built-in examples').toBeGreaterThan(3);

  await drawer.getByTestId('examples-search').fill('zzzz-no-such-example');
  await expect(drawer.getByTestId('examples-no-match'), 'a search with no hit says so').toBeVisible();
  await drawer.getByTestId('examples-search').fill('');
  await expect(cards).toHaveCount(total);

  const traffic = drawer.locator('button.examples-gallery-card[data-example-id="traffic"]');
  await expect(traffic, 'the traffic-light example should be listed').toBeVisible();
  await traffic.click();
  await expect(page, 'opening an example creates a project and opens it').toHaveURL(/\/editor\/.+/, { timeout: wait(15_000) });
  await expect(page.locator('.files-list'), 'the example brings its testbench').toContainText('traffic_light_tb');
});

test('search filters by name and description; the last opened project comes first', async ({ page }) => {
  const projects = new ProjectsPage(page);
  const older = unique('c2-older'), newer = unique('c2-newer');
  await projects.createProject(older);
  await projects.createProject(newer);
  await describe(page, projects, older, 'C2 alpha description');
  await describe(page, projects, newer, 'C2 beta description');

  await projects.goto();
  await projects.searchInput.fill('alpha description');
  await expect(projects.cardByName(older), 'searching a description should keep its project').toBeVisible();
  await expect(projects.cardByName(newer), 'and hide the others').toHaveCount(0);
  await projects.searchClear.click();
  await expect(projects.cardByName(newer)).toBeVisible();

  await projects.openProject(older);
  await expect(page.getByTestId('editor-topbar')).toContainText(older);
  // Back through the rail, as a person does: the editor records the opening in this circuit (a
  // page.goto starts another one, which may read the list before that write lands).
  await page.getByTestId('rail-projects').click();
  await expect(projects.headerTitle).toBeVisible();
  const first = page.locator('[data-testid^="project-row-"]').first();
  await expect(first, 'the project opened last should be the first row').toContainText(older);
});

test('⋯ › Details edits the name and the description; an empty name is refused with its reason', async ({ page }) => {
  const projects = new ProjectsPage(page);
  const name = unique('c2-details'), renamed = unique('c2-renamed');
  await projects.createProject(name);
  await projects.goto();
  const id = await rowId(projects, name);

  await rowMenu(page, id, 'details');
  const drawer = page.locator('[data-testid="projects-details-drawer"].is-open');
  await expect(drawer).toBeVisible();
  const nameInput = drawer.getByTestId('project-details-name');
  await nameInput.fill('');
  await expect(nameInput, 'an empty name should be marked invalid').toHaveAttribute('aria-invalid', 'true');
  await expect(drawer.locator('.project-form__validation[role=alert]'), 'an empty name should say why it is refused').not.toBeEmpty();
  await expect(drawer.getByTestId('project-details-save'), 'saving should be refused while the name is empty').toBeDisabled();

  await drawer.getByTestId('project-details-name').fill(renamed);
  await drawer.getByTestId('project-details-description').fill('after');
  await drawer.getByTestId('project-details-save').click();
  await expect(projects.cardByName(renamed), 'the row should show the new name').toBeVisible();
  await expect(projects.cardByName(renamed)).toContainText('after');
});

test('⋯ › Export downloads a .kmila that imports back as a project and as a sample', async ({ page }) => {
  const projects = new ProjectsPage(page);
  const name = unique('c2-export');
  await projects.createProject(name);
  await projects.goto();
  const id = await rowId(projects, name);

  const file = await downloadOf(page, () => rowMenu(page, id, 'export'), 'export of the project');
  expect(file.name, 'the package should be a .kmila named after the project').toMatch(new RegExp(`^${name}.*\\.kmila$`));
  const json = JSON.parse(file.text);
  expect(JSON.stringify(json), 'the package should carry the project name').toContain(name);
  const saved = path.join(test.info().outputDir, file.name);
  fs.mkdirSync(path.dirname(saved), { recursive: true });
  fs.writeFileSync(saved, file.bytes);

  // As a project: it opens in the editor.
  const before = await rowCount(page);
  await page.getByTestId('projects-import').click();
  const drawer = page.locator('[data-testid="projects-import-drawer"].is-open');
  await drawer.locator('[data-testid="projects-import-file-pick"] input[type=file]').setInputFiles(saved);
  await drawer.getByTestId('import-mode-project').check();
  await drawer.getByTestId('import-mode-confirm').click();
  await expect(page, 'importing as a project opens it in the editor').toHaveURL(/\/editor\/.+/, { timeout: wait(15_000) });
  await projects.goto();
  await expect(page.locator('[data-testid^="project-row-"]'), 'the import should add one project').toHaveCount(before + 1);

  // As a sample: it shows under «your examples» in the gallery, and can be deleted there.
  const sampleTitle = unique('c2-sample');
  await page.getByTestId('projects-import').click();
  await drawer.locator('[data-testid="projects-import-file-pick"] input[type=file]').setInputFiles(saved);
  await drawer.getByTestId('import-mode-sample').check();
  const title = drawer.getByTestId('import-sample-title');
  await expect(title, 'the sample title should start as the package\'s project name').toHaveValue(new RegExp(name));
  await title.fill('');
  await expect(drawer.getByTestId('import-mode-confirm'), 'a sample needs a title before it can be saved').toBeDisabled();
  await title.fill(sampleTitle);
  await drawer.getByTestId('import-mode-confirm').click();
  await expect(page.locator('[data-testid^="project-row-"]'), 'keeping it as a sample adds no project').toHaveCount(before + 1);

  await page.keyboard.press('Escape');
  await page.getByTestId('projects-examples').click();
  const gallery = page.locator('[data-testid="projects-examples-drawer"].is-open');
  const sample = gallery.locator('li.exg__saved', { hasText: sampleTitle });
  await expect(sample, 'the sample should be listed under «your examples»').toBeVisible();
  await sample.locator('.exg__delete').click();
  await gallery.getByTestId('examples-delete-confirm').click();
  await expect(sample, 'a deleted sample leaves the gallery').toHaveCount(0);
});

test('importing a broken file says what is wrong and imports nothing', async ({ page }) => {
  const bad = path.join(test.info().outputDir, 'roto.kmila');
  fs.mkdirSync(path.dirname(bad), { recursive: true });
  fs.writeFileSync(bad, '{ "name": "roto", "files": [ ');
  await page.goto('/projects');
  const before = await rowCount(page);
  await page.getByTestId('projects-import').click();
  const drawer = page.locator('[data-testid="projects-import-drawer"].is-open');
  await drawer.locator('[data-testid="projects-import-file-pick"] input[type=file]').setInputFiles(bad);
  const error = drawer.getByTestId('projects-import-file-error');
  await expect(error, 'a broken package should be refused with a visible reason').toBeVisible();
  const text = (await error.innerText()).trim();
  expect(text, `the reason should say where the JSON breaks (line or position), not just «failed»: «${text}»`).toMatch(/\d/);
  await page.keyboard.press('Escape');
  await expect(page.locator('[data-testid^="project-row-"]'), 'nothing should be imported').toHaveCount(before);
});

test('⋯ › Remove asks first: cancel keeps the project, confirm removes it', async ({ page }) => {
  const projects = new ProjectsPage(page);
  const name = unique('c2-remove');
  await projects.createProject(name);
  await projects.goto();
  // removeProject does nothing when the row is not there yet, and the list loads after the page.
  await expect(projects.cardByName(name), 'the new project is listed').toBeVisible({ timeout: wait(10_000) });
  await projects.removeProject(name, 'no');
  await projects.removeProject(name, 'yes');
  await expect(projects.cardByName(name)).toHaveCount(0);
});

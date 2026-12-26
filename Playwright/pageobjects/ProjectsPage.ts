import { expect, Locator, Page } from '@playwright/test';
import { ConfirmDialog } from './ConfirmDialog';
import { wait } from '../fixtures/funcTime';

/**
 * ProjectsPage — /projects (Kmila.Shared/Pages/ProjectsView.razor) and the
 * «Nuevo proyecto» drawer (Components/NewProjectGallery.razor).
 *
 * Selectors are `data-testid`s (locale-independent, not tied to styling).
 * Since UI1 the projects are rows of one list, each row's actions live in
 * its ⋯ menu, and creating a project happens in a drawer (`/projects/create`
 * opens it).
 */
export class ProjectsPage {
  readonly headerTitle: Locator;
  readonly searchInput: Locator;
  readonly searchClear: Locator;
  readonly createCta: Locator;
  readonly sampleCta: Locator;
  readonly grid: Locator;
  readonly emptyState: Locator;
  readonly noMatch: Locator;

  // «Nuevo proyecto» drawer — template gallery
  readonly modalNameInput: Locator;
  readonly modalSubmit: Locator;
  readonly modalAutoImport: Locator;

  constructor(readonly page: Page) {
    this.headerTitle = page.getByTestId('projects-bar').locator('h1');
    this.searchInput = page.getByTestId('projects-search');
    this.searchClear = page.getByTestId('projects-search-clear');
    this.createCta = page.getByTestId('projects-new');
    this.sampleCta = page.getByTestId('projects-examples');
    this.grid = page.getByTestId('projects-list');
    this.emptyState = page.getByTestId('projects-empty');
    this.noMatch = page.getByTestId('projects-no-match');

    this.modalNameInput = page.getByTestId('new-project-name');
    this.modalSubmit = page.getByTestId('new-project-create');
    this.modalAutoImport = page.getByTestId('new-project-library');
  }

  templateCard(id: string): Locator {
    return this.page.getByTestId(`new-project-template-${id}`);
  }

  async goto() {
    await this.page.goto('/projects');
    await expect(this.headerTitle).toBeVisible();
  }

  /** The project's row (its id is unknown to the test, so it is found by its name). */
  cardByName(name: string): Locator {
    return this.page
      .locator('[data-testid^="project-row-"]')
      .filter({ has: this.page.locator('a', { hasText: name }) });
  }

  /**
   * Create a project in the «Nuevo proyecto» drawer. By default it picks
   * `empty` (single multi-file scaffold, no library auto-import). Pass
   * `templateId` to choose a different one and `registerAsLibrary` for the
   * library template's checkbox.
   *
   * After submit we land on /editor/{id}; this returns to /projects so the
   * callers can assert on the new row.
   */
  async createProject(
    name: string,
    optsOrDescription: string | { templateId?: string; registerAsLibrary?: boolean; description?: string } = {},
  ) {
    // Accept either the legacy `(name, description)` form or the
    // `(name, { templateId, registerAsLibrary, … })` form.
    const opts: { templateId?: string; registerAsLibrary?: boolean; description?: string } =
      typeof optsOrDescription === 'string' ? { description: optsOrDescription } : optsOrDescription;
    const templateId = opts.templateId ?? 'empty';
    await this.page.goto('/projects/create');
    await expect(this.modalNameInput).toBeVisible({ timeout: wait(15_000) });

    // Pick the requested template (Empty is preselected, but selecting again is idempotent).
    await this.templateCard(templateId).click();

    await this.modalNameInput.fill(name);

    if (opts.registerAsLibrary && templateId === 'library') {
      await this.modalAutoImport.check();
    }

    await this.modalSubmit.click();

    // The drawer navigates straight to the new project's editor on success.
    // Creating a project is the slowest write of the suite on the homelab's .4 (SD card): these waits scale with
    // KMILA_FUNC_TIME_FACTOR like the rest (user decision 2026-12-25); on the Mac the factor is 1.
    await this.page.waitForURL(/\/editor\/.+/, { timeout: wait(15_000) });

    await this.page.goto('/projects');
    await expect(this.cardByName(name)).toBeVisible({ timeout: wait(10_000) });
  }

  /**
   * Removes a project via its row's ⋯ menu › Eliminar. `confirm` lets a test
   * exercise the cancel path. Best-effort — if the row isn't present, returns
   * silently.
   */
  async removeProject(name: string, confirm: 'yes' | 'no' = 'yes') {
    const card = this.cardByName(name);
    if (!(await card.isVisible().catch(() => false))) return;

    await card.locator('[data-testid^="project-menu-"]').click();
    await this.page.locator('[data-testid^="project-remove-"]:visible').click();

    const dialog = new ConfirmDialog(this.page);
    await expect(dialog.root).toBeVisible();

    if (confirm === 'yes') {
      await dialog.confirmDanger.click();
      await expect(card).toBeHidden({ timeout: 10_000 });
    } else {
      await dialog.cancelSecondary.click();
      await expect(dialog.root).toBeHidden();
      await expect(card).toBeVisible();
    }
  }

  async openProject(name: string) {
    await this.cardByName(name).locator('a').first().click();
    await this.page.waitForURL(/\/editor\/.+/);
  }
}

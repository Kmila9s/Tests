import { test, expect, unique, wait } from '../../../fixtures/func';
import { HomePage } from '../../../pageobjects/HomePage';
import { ProjectsPage } from '../../../pageobjects/ProjectsPage';

/**
 * Leaving the editor while Monaco is still being created (App KCodeEditor). BlazorMonaco's first after-render awaits
 * the browser before it creates the editor; a page change in that gap disposed its .NET reference and the
 * ObjectDisposedException ended the circuit, so the page the user went to stopped answering (seen in inicio.spec
 * «Continue», 2026-12-25). The fixture fails the test on any browser error, and the server log budget on any
 * unexpected warning, so each round checks both.
 */
test('leaving the editor right as it opens keeps the App answering', async ({ page }) => {
  const projects = new ProjectsPage(page);
  const home = new HomePage(page);
  const name = unique('c3-leave');
  await projects.createProject(name);
  for (let round = 1; round <= 12; round++) {
    await home.railItem('projects').click();
    await projects.openProject(name);
    await home.railItem('home').click();
    await expect(home.root, `round ${round}: Inicio should answer right after leaving the editor`)
      .toBeVisible({ timeout: wait(10_000) });
  }
});

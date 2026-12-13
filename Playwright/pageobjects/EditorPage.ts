import { expect, Locator, Page } from '@playwright/test';
import { FilesCard } from './FilesCard';

/** The panels the old dock had, and where each lives in the UI1 editor. */
export type DockTab = 'Entities' | 'Schematic' | 'Flow' | 'Ports' | 'Waveforms' | 'Runs' | 'Files' | 'Output';

/**
 * EditorPage — /editor/{id} (Kmila.Shared/Pages/Editor.razor, «B · Estudio»).
 *
 * Since UI1 there is no dock: the files and the design outline are the tree
 * at the start (a drawer below 48em), the waves, problems and output are the
 * timeline's tabs, and the simulation settings are in the inspector. The
 * Output and Problems tabs and the inspector exist only in Advanced mode, so
 * `waitForReady` switches the editor to Advanced (the mode the old dock
 * matched) before the specs use it.
 */
export class EditorPage {
  readonly root: Locator;
  readonly workbench: Locator;
  readonly files: FilesCard;
  readonly tree: Locator;
  readonly timelineTabs: Locator;

  constructor(readonly page: Page) {
    this.root = page.getByTestId('editor-topbar');
    this.workbench = page.locator('.ed-main');
    this.files = new FilesCard(page);
    this.tree = page.getByTestId('design-tree');
    this.timelineTabs = page.getByTestId('timeline-tabs');
  }

  async waitForReady() {
    await expect(this.root).toBeVisible({ timeout: 15_000 });
    const mode = await this.page.evaluate(() => localStorage.getItem('kmila-ui-mode'));
    if (mode !== 'advanced') {
      await this.page.evaluate(() => localStorage.setItem('kmila-ui-mode', 'advanced'));
      await this.page.reload();
      await expect(this.root).toBeVisible({ timeout: 15_000 });
    }
    await expect(this.workbench).toBeVisible();
    await expect(this.timelineTabs).toBeVisible({ timeout: 10_000 });
  }

  /**
   * Show the panel that replaced one of the old dock's tabs: the files and
   * entities are the tree, the output and waves are timeline tabs, the
   * schematic and flow are the Circuit view. The ports (the inspector's
   * stimuli) and the runs (the timeline's picker) have no single panel to
   * show, and fail with where to look instead.
   */
  async openDockTab(tabId: DockTab) {
    switch (tabId) {
      case 'Files':
      case 'Entities': {
        const target = tabId === 'Files' ? this.files.root : this.page.getByTestId('design-outline');
        if (!(await target.isVisible().catch(() => false))) {
          await this.page.getByTestId('editor-tree-toggle').click();
        }
        await expect(target).toBeVisible({ timeout: 5_000 });
        return;
      }
      case 'Output':
      case 'Waveforms': {
        await this.showTimelineTab(tabId === 'Output' ? 'output' : 'waves');
        return;
      }
      case 'Schematic':
      case 'Flow': {
        // Both drawings are the Circuit view now, switched by its segmented control.
        await this.page.getByTestId('view-circuit').click();
        await expect(this.page.getByTestId('circuit-view')).toBeVisible({ timeout: 10_000 });
        await this.page.getByTestId(tabId === 'Flow' ? 'circuit-flow' : 'circuit-schematic').click();
        return;
      }
      default:
        throw new Error(
          `openDockTab('${tabId}'): UI1 retired the dock and this panel has no tab of its own ` +
            `(Ports → the inspector's stimuli; Runs → the timeline's 'timeline-runs' picker). ` +
            `Update the spec to drive that control.`,
        );
    }
  }

  /** Select a timeline tab and wait until it is the one shown (the editor may switch it after a build). */
  async showTimelineTab(tab: 'waves' | 'problems' | 'output') {
    const btn = this.page.getByTestId(`timeline-tab-${tab}`);
    const panel = this.page.locator(`.ed-tl__panel[data-panel="${tab}"]`);
    if (await this.page.getByTestId('timeline-fold').getAttribute('aria-expanded') === 'false') {
      await this.page.getByTestId('timeline-fold').click();
    }
    await expect
      .poll(
        async () => {
          await btn.click().catch(() => 0);
          await this.page.waitForTimeout(300);
          return panel.isVisible();
        },
        { timeout: 15_000, intervals: [300, 600, 1000] },
      )
      .toBe(true);
  }
}

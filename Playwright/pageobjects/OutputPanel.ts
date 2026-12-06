import { expect, Locator, Page } from '@playwright/test';

/**
 * OutputPanel — the build log (Kmila.Shared/Components/OutputPanel.razor),
 * shown since UI1 in the timeline's Output tab (Advanced mode).
 */
export class OutputPanel {
  readonly root: Locator;
  readonly rows: Locator;
  readonly successRows: Locator;
  readonly dangerRows: Locator;
  readonly warningRows: Locator;
  readonly infoRows: Locator;

  constructor(readonly page: Page) {
    this.root = page.locator('.ed-tl__panel[data-panel="output"] .output-panel');
    this.rows = this.root.locator('li.output-row');
    this.successRows = this.root.locator('li.output-row--success');
    this.dangerRows = this.root.locator('li.output-row--danger');
    this.warningRows = this.root.locator('li.output-row--warning');
    this.infoRows = this.root.locator('li.output-row--info');
  }

  /**
   * The editor may switch the timeline's tab when a build ends (to Problems
   * on errors), so keep selecting Output while polling for the row.
   */
  private async pollFor(variantClass: string, timeoutMs: number) {
    await expect
      .poll(
        async () => {
          await this.page.getByTestId('timeline-tab-output').click().catch(() => 0);
          await this.page.waitForTimeout(250);
          return await this.root.locator(`li.${variantClass}`).count();
        },
        { timeout: timeoutMs, intervals: [500, 1000, 2000] },
      )
      .toBeGreaterThan(0);
  }

  async waitForSuccess(timeoutMs = 60_000) {
    await this.pollFor('output-row--success', timeoutMs);
  }

  async waitForError(timeoutMs = 60_000) {
    await this.pollFor('output-row--danger', timeoutMs);
  }
}

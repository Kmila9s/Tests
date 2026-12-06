import { expect, Locator, Page } from '@playwright/test';

/**
 * RunBar — the run controls of the UI1 editor. The old RunBar component was
 * retired; its controls now live in:
 *   - the editor's top bar (`editor-topbar`): Save (`editor-save`, shown only
 *     with unsaved changes), Simulate/Stop (`editor-run`) and the ⋯ menu,
 *     whose «Revisar sintaxis» (`editor-more-check`) is the old Build;
 *   - the inspector's Simulation section (Advanced; `inspector-sim-edit`
 *     opens its form): FPGA (`sim-settings-fpga`, `.is-missing` without one),
 *     time (`sim-settings-time`) and clock (`sim-settings-clock`);
 *   - the FPGA drawer (`editor-fpga-drawer`) with `fpga-option` rows.
 *
 * Build is refused without an FPGA; call pickFirstFpga before build/run.
 * EditorPage.waitForReady puts the editor in Advanced, where the inspector exists.
 */
export class RunBar {
  readonly root: Locator;
  readonly fpgaChip: Locator;
  readonly saveBtn: Locator;
  readonly buildBtn: Locator;
  readonly runBtn: Locator;
  readonly stopBtn: Locator;
  readonly timeInput: Locator;
  readonly clockInput: Locator;

  readonly moreBtn: Locator;
  readonly simEdit: Locator;
  readonly fpgaDrawer: Locator;
  readonly fpgaOptions: Locator;

  constructor(readonly page: Page) {
    this.root = page.getByTestId('editor-topbar');
    this.fpgaChip = page.getByTestId('sim-settings-fpga');
    this.saveBtn = page.getByTestId('editor-save');
    this.buildBtn = page.getByTestId('editor-more-check');
    this.runBtn = page.getByTestId('editor-run');
    this.stopBtn = page.locator('[data-testid="editor-run"].is-running');
    this.timeInput = page.getByTestId('sim-settings-time');
    this.clockInput = page.getByTestId('sim-settings-clock');

    this.moreBtn = page.getByTestId('editor-more');
    this.simEdit = page.getByTestId('inspector-sim-edit');
    this.fpgaDrawer = page.locator('.k-drawer.is-open[data-testid="editor-fpga-drawer"]');
    this.fpgaOptions = page.getByTestId('fpga-option');
  }

  /** Open the inspector's simulation form (FPGA, time, clock) if it is showing the summary. */
  async openSimSettings() {
    if (await this.fpgaChip.isVisible().catch(() => false)) return;
    await expect(this.simEdit).toBeVisible({ timeout: 10_000 });
    await this.simEdit.click();
    await expect(this.fpgaChip).toBeVisible({ timeout: 5_000 });
  }

  async hasFpga(): Promise<boolean> {
    await this.openSimSettings();
    return !(await this.fpgaChip.evaluate((el) => el.classList.contains('is-missing')));
  }

  /** Ensure an FPGA is selected. If one is already picked, no-op; otherwise pick the first option. */
  async pickFirstFpga() {
    if (await this.hasFpga()) return;

    await this.fpgaChip.click();
    await expect(this.fpgaDrawer).toBeVisible({ timeout: 10_000 });
    await expect(this.fpgaOptions.first()).toBeVisible({ timeout: 10_000 });
    await this.fpgaOptions.first().click();
    await expect(this.fpgaDrawer).toBeHidden({ timeout: 10_000 });

    await expect.poll(async () => this.hasFpga(), { timeout: 10_000 }).toBe(true);
  }

  /** «Revisar sintaxis» in the ⋯ menu: the build without a run. */
  async build() {
    await this.moreBtn.click();
    await expect(this.buildBtn).toBeEnabled({ timeout: 15_000 });
    await this.buildBtn.click();
  }

  /** Wait until the run button no longer shows the building spinner. */
  async waitForBuildIdle(timeoutMs = 60_000) {
    await expect(this.runBtn.locator('.spinner-border')).toHaveCount(0, { timeout: timeoutMs });
  }

  /**
   * Save the open file. The save button only exists with unsaved changes; an
   * edit made just before marks the file dirty a moment later, so give it time
   * to appear before deciding the file is already saved.
   */
  async save() {
    await this.saveBtn.waitFor({ state: 'visible', timeout: 3_000 }).catch(() => undefined);
    if (await this.saveBtn.isVisible()) await this.saveBtn.click();
    await expect(this.saveBtn).toBeHidden({ timeout: 5_000 });
  }
}

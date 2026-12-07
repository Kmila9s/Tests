import { test, expect, Page } from '@playwright/test';
import { EditorPage } from '../../pageobjects/EditorPage';
import { RunBar } from '../../pageobjects/RunBar';
import { Monaco } from '../../pageobjects/Monaco';
import { ConfirmDialog } from '../../pageobjects/ConfirmDialog';
import { OutputPanel } from '../../pageobjects/OutputPanel';

/**
 * UI2-B2 (queue P5): in testbench mode, Run compiles first and a failed compile stays a compile
 * error — the testbench does not start and Problems says why. Once the code is fixed, the same
 * Run compiles and runs the testbench. Uses the «Traffic light FSM» example, which opens in
 * testbench mode with traffic_light_tb.vhd.
 */
test.describe('UI2-B · a failed compile does not run the testbench', () => {
  test.setTimeout(240_000);

  /** The Output rows; the editor may switch to Problems when a build fails, so Output is selected again. */
  async function outputRows(page: Page): Promise<string[]> {
    await page.getByTestId('timeline-tab-output').click().catch(() => 0);
    const texts = await new OutputPanel(page).rows.allInnerTexts();
    return texts.map((t) => t.replace(/\s+/g, ' ').trim());
  }

  test('testbench mode: typo in a library stops at the compile error; fixed code runs', async ({ page }) => {
    await page.goto('/projects');
    await expect(page.getByTestId('projects-bar')).toBeVisible({ timeout: 20_000 });
    await page.getByTestId('projects-examples').click();
    const gallery = page.getByTestId('examples-gallery');
    if (!(await gallery.waitFor({ state: 'visible', timeout: 3_000 }).then(() => true).catch(() => false))) {
      await page.getByTestId('projects-examples').click();
    }
    await page.locator('button.examples-gallery-card[data-example-id="traffic"]').click();
    await page.waitForURL(/\/editor\/\d+/, { timeout: 60_000 });
    const projectId = page.url().match(/\/editor\/(\d+)/)![1];

    try {
      const editor = new EditorPage(page);
      const runbar = new RunBar(page);
      const monaco = new Monaco(page);
      await editor.waitForReady();
      await runbar.pickFirstFpga();
      await editor.openDockTab('Files');
      await editor.files.openFile('main.vhd');
      const original = await monaco.getValue();
      const broken = original.replace(/(use\s+ieee\.std_logic_1164\.all;)/i, '$1\nuse ieee.NUMERSTD.all;');
      expect(broken, 'the example must have a std_logic_1164 use clause to place the typo after').not.toBe(original);

      // Broken: Run compiles, fails, and stops before the testbench.
      await monaco.setValue(broken);
      await runbar.save();
      await runbar.runBtn.click();
      await expect.poll(async () => (await outputRows(page)).some((r) => r.includes('NUMERSTD')),
        { timeout: 60_000, message: 'the Output never showed the failed compile naming NUMERSTD' }).toBe(true);
      await page.waitForTimeout(3_000);
      const rows = await outputRows(page);
      expect(rows.some((r) => r.includes('traffic_light_tb.vhd')),
        `the testbench started after a failed compile; Output rows:\n${rows.join('\n')}`).toBe(false);
      await editor.showTimelineTab('problems');
      await expect(page.locator('.ed-tl__panel[data-panel="problems"]'),
        'Problems must list the failed compile with its reason').toContainText('NUMERSTD');

      // Fixed: the same Run compiles and runs the testbench.
      await editor.files.openFile('main.vhd');
      await monaco.setValue(original);
      await runbar.save();
      await runbar.runBtn.click();
      await expect.poll(async () => (await outputRows(page)).some((r) => r.includes('traffic_light_tb.vhd')),
        { timeout: 60_000, message: 'with the code fixed, Run never started the testbench' }).toBe(true);
      await expect(runbar.stopBtn, 'the testbench run did not finish').toHaveCount(0, { timeout: 90_000 });
    } finally {
      await page.goto('/projects');
      const menu = page.getByTestId(`project-menu-${projectId}`);
      if (await menu.isVisible({ timeout: 10_000 }).catch(() => false)) {
        await menu.click();
        await page.getByTestId(`project-remove-${projectId}`).click();
        await new ConfirmDialog(page).confirmDanger.click();
      }
    }
  });
});

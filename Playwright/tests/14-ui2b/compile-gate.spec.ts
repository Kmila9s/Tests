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

  /**
   * Opens the «Traffic light FSM» example, breaks main.vhd with <mutate>, and checks that Run stops at the failed
   * compile — Output and Problems name <marker> and the testbench never starts — and that the fixed code runs it.
   */
  async function brokenCompileStopsTheTestbench(page: Page, mutate: (original: string) => string, marker: (broken: string) => string) {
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
      const broken = mutate(original);
      expect(broken, 'the example\'s main.vhd must have the text the case breaks').not.toBe(original);
      const reason = marker(broken);

      // Broken: Run compiles, fails, and stops before the testbench.
      await monaco.setValue(broken);
      await runbar.save();
      await runbar.runBtn.click();
      await expect.poll(async () => (await outputRows(page)).some((r) => r.includes(reason)),
        { timeout: 60_000, message: `the Output never showed the failed compile naming ${reason}` }).toBe(true);
      await page.waitForTimeout(3_000);
      const rows = await outputRows(page);
      expect(rows.some((r) => r.includes('traffic_light_tb.vhd')),
        `the testbench started after a failed compile; Output rows:\n${rows.join('\n')}`).toBe(false);
      await editor.showTimelineTab('problems');
      await expect(page.locator('.ed-tl__panel[data-panel="problems"]'),
        'Problems must list the failed compile with its reason').toContainText(reason);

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
  }

  test('testbench mode: typo in a library stops at the compile error; fixed code runs', async ({ page }) => {
    // Expected failure (user decision 2026-12-13): since v3.2.7 (queue M1) an unknown `use` is a rejection of the
    // check (GHDL-UNKNOWN-UNIT) and the run goes on (rule 26), so this no longer stops the compile. The intent is
    // covered by the syntax-error case below.
    test.fail(true, 'since v3.2.7 an unknown use clause no longer stops the run (rule 26); see the syntax-error case');
    await brokenCompileStopsTheTestbench(page,
      (original) => original.replace(/(use\s+ieee\.std_logic_1164\.all;)/i, '$1\nuse ieee.NUMERSTD.all;'),
      () => 'NUMERSTD');
  });

  test('testbench mode: a syntax error stops at the compile error; fixed code runs', async ({ page }) => {
    // The case added by the user's decision of 2026-12-13: an error that stops the load, with the same intent.
    // `entity traffic_light iss` does not parse (PARSE-ERROR, "found 'iss'"): the load stops there.
    await brokenCompileStopsTheTestbench(page,
      (original) => original.replace(/^(\s*entity\s+\w+\s+)is\b/im, '$1iss'),
      () => "'iss'");
  });
});

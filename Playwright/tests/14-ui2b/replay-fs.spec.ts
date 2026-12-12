import { test, expect } from '@playwright/test';
import { ProjectsPage } from '../../pageobjects/ProjectsPage';
import { EditorPage } from '../../pageobjects/EditorPage';
import { Monaco } from '../../pageobjects/Monaco';
import { RunBar } from '../../pageobjects/RunBar';

/**
 * UI2-B4b: the step-by-step replay in femtoseconds. Each instant is its own step (1.003 ns is
 * not merged into ns 1) and the shared cursor goes to the step's exact instant, so the signal
 * card (which reads the cursor, like the schematic's wire values) shows the value of that
 * instant: inside the glitch of «a» at 5.1 ns it reads 1. Before, the step was the whole ns
 * and the cursor sat at its start (5 ns), where «a» is 0.
 */
const PS_VHDL = `library ieee;
use ieee.std_logic_1164.all;

entity ps_steps is
end entity;

architecture sim of ps_steps is
  signal a : std_logic := '0';
begin
  process
  begin
    wait for 1 ns;
    a <= '1' after 3 ps;
    wait for 2 ns;
    a <= '0';
    wait for 2 ns;
    a <= '1' after 100 ps, '0' after 600 ps;
    wait;
  end process;
end architecture;
`;

test.describe('UI2-B4b · step-by-step replay in femtoseconds', () => {
  test.setTimeout(240_000);

  test('each sub-ns instant is a step and the signal card reads that instant', async ({ page }) => {
    const projectName = `replay-fs-${Date.now()}`;
    const projects = new ProjectsPage(page);
    await projects.goto();
    await projects.createProject(projectName, 'UI2-B4b replay in fs');
    await projects.openProject(projectName);

    try {
      const editor = new EditorPage(page);
      const runbar = new RunBar(page);
      const monaco = new Monaco(page);
      await editor.waitForReady();
      await runbar.pickFirstFpga();
      await runbar.openSimSettings();
      await page.getByTestId('sim-settings-scale').selectOption('NS');
      await runbar.timeInput.fill('10');
      await runbar.timeInput.press('Tab');

      await editor.openDockTab('Files');
      await editor.files.createFile('ps_steps', 'vhdl');
      await editor.files.openFile('ps_steps.vhdl');
      await monaco.setValue(PS_VHDL);
      await runbar.save();
      await editor.files.toggleEntryPoint('ps_steps.vhdl');

      await expect(runbar.runBtn).toBeEnabled({ timeout: 15_000 });
      await runbar.runBtn.click();
      await editor.openDockTab('Waveforms');
      await expect(runbar.stopBtn, 'the run did not finish').toHaveCount(0, { timeout: 60_000 });

      // Select «a»: the inspector's signal card reads the shared cursor.
      await page.locator('[data-testid="wave-label"][title="a"]').first().click();
      const card = page.getByTestId('signal-summary');
      await expect(card, 'clicking the row «a» should open its signal card in the inspector').toBeVisible({ timeout: 10_000 });

      const transport = page.getByTestId('replay-transport');
      const time = page.getByTestId('replay-transport-time');
      const forward = page.getByTestId('replay-transport-forward');
      await expect(transport, 'the step-by-step controls should appear after the run').toBeVisible({ timeout: 15_000 });

      // The steps, in order: 0, 1.003 ns, 3 ns, 5.1 ns, 5.6 ns. Read each one.
      const seen: string[] = [];
      await forward.click(); // the first control enters the replay on its first step
      for (let i = 0; i < 8 && !seen.includes('5.6 ns'); i++) {
        await expect(time).not.toHaveText('', { timeout: 5_000 });
        const t = (await time.textContent())?.trim() ?? '';
        if (seen[seen.length - 1] !== t) seen.push(t);
        if (t === '5.1 ns') {
          const value = card.locator('.ed-sig__value');
          await expect(value.locator('strong'), `at the step of 5.1 ns «a» is inside its glitch and reads 1; steps seen: ${seen.join(', ')}`).toHaveText('1');
          await expect(value, 'the card should read the value at the step\'s instant, 5.1 ns (before: the start of ns 5)').toContainText('5.1 ns');
        }
        if (await forward.isDisabled()) break;
        await forward.click();
        await expect.poll(async () => (await time.textContent())?.trim(), { timeout: 5_000 }).not.toBe(t);
      }
      expect(seen, 'the replay should step through every instant, the sub-ns ones apart').toEqual(['0 ns', '1.003 ns', '3 ns', '5.1 ns', '5.6 ns']);
    } finally {
      await projects.goto();
      await projects.removeProject(projectName);
    }
  });
});

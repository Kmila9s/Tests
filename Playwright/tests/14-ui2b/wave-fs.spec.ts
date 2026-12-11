import { test, expect } from '@playwright/test';
import * as fs from 'fs';
import { ProjectsPage } from '../../pageobjects/ProjectsPage';
import { EditorPage } from '../../pageobjects/EditorPage';
import { Monaco } from '../../pageobjects/Monaco';
import { RunBar } from '../../pageobjects/RunBar';

/**
 * UI2-B4 (queue P2): the waveform keeps instants in femtoseconds. A change `after 3 ps` is
 * exported at its instant (1.003 ns = #1003 in 1ps units) and the viewer zooms below one
 * nanosecond: the ruler then reads sub-ns instants instead of repeating the same whole ns.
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
    wait;
  end process;
end architecture;
`;

test.describe('UI2-B · waveform in femtoseconds', () => {
  test.setTimeout(240_000);

  test('a 3 ps delay is exported at its instant and the ruler zooms below 1 ns', async ({ page }) => {
    const projectName = `wave-fs-${Date.now()}`;
    const projects = new ProjectsPage(page);
    await projects.goto();
    await projects.createProject(projectName, 'UI2-B4 waveform in fs');
    await projects.openProject(projectName);

    try {
      const editor = new EditorPage(page);
      const runbar = new RunBar(page);
      const monaco = new Monaco(page);
      await editor.waitForReady();
      await runbar.pickFirstFpga();
      await runbar.openSimSettings();
      await page.getByTestId('sim-settings-scale').selectOption('NS');
      await runbar.timeInput.fill('20');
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
      const ruler = page.locator('.waveform-viewer svg.waveform-svg--ruler').first();
      await expect(ruler, 'the waveform ruler never appeared after the run').toBeVisible({ timeout: 60_000 });
      await expect(runbar.stopBtn, 'the run did not finish').toHaveCount(0, { timeout: 60_000 });

      // The viewer's VCD writes the change at its instant: 1.003 ns is #1003 in 1ps units.
      const vcdBtn = page.locator('.waveform-viewer__actions button', { hasText: 'VCD' }).first();
      const [download] = await Promise.all([page.waitForEvent('download'), vcdBtn.click()]);
      const vcd = fs.readFileSync((await download.path())!, 'utf8');
      expect(vcd, `the VCD should use 1ps (every instant is a whole picosecond):\n${vcd}`).toContain('$timescale 1ps $end');
      expect(vcd, `the VCD should hold the change of «a» at 1.003 ns as #1003:\n${vcd}`).toMatch(/^#1003$/m);

      // Zoom in until one division of the ruler is below 1 ns.
      const zoomIn = page.locator('.waveform-viewer__toolbar button[aria-label="Acercar"], .waveform-viewer__toolbar button[aria-label="Zoom in"]').first();
      for (let i = 0; i < 8; i++) {
        await zoomIn.click();
        await page.waitForTimeout(250);
      }
      // The poll returns "ok", or the labels it read so a failure shows them.
      await expect.poll(async () => {
        const labels = (await ruler.locator('text').allTextContents()).map((t) => t.trim());
        const ok = labels.some((l) => /\d\.\d+ ns|\d ps/.test(l)) && new Set(labels).size === labels.length;
        return ok ? 'ok' : labels.join(' | ');
      }, { timeout: 15_000, message: 'the zoomed ruler should read distinct sub-ns instants (it showed the labels received)' }).toBe('ok');
    } finally {
      await projects.goto();
      await projects.removeProject(projectName);
    }
  });
});
